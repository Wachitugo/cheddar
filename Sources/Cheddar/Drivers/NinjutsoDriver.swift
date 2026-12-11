import Foundation

/// Ninjutso con el protocolo NinjaForce WebHID (feature report `0x06` en la colección `0xFF01`):
/// Sora V3 (`093A:EB02`, cable `093A:E010` receiver) y Ten / Ten Air (`093A:EB01`,
/// cable `093A:E020` receiver).
///
/// Documentado por HaloBattery (MIT, probado en el Sora V3 por receptor y cable) a partir de los
/// codecs de OpenMouse-Project/mouse-protocol, y por ninjutso-battery-tray (DrStopor) y
/// ferloom/Wireless-Device-Battery-Monitor (GPL-3.0, solo hechos, `ninjutso.rs`) para el Ten:
/// - Online:  `06 13 00 00 01 00…` → `06 13 … <0/1>` en el byte 8 (solo Ten / Ten Air).
/// - Batería: `06 12 00 00 01 00…` → respuesta `06 12 00 00 01 00 01 00 <nivel>`.
/// - Carga:   `06 11 00 00 01 00…` → respuesta `06 11 00 00 01 00 01 00 <0/1>`.
struct NinjutsoDriver: BatteryDriver {
    let id = "ninjutso-sora-v3"  // id estable (preferencias guardadas)
    let displayName = "Ninjutso (NinjaForce)"
    let brand = "Ninjutso"
    let status = DriverStatus.experimental

    struct Model { let name: String; let asksOnline: Bool }

    static let models: [Int: Model] = [
        0xEB02: Model(name: "Ninjutso Sora V3", asksOnline: false),
        0xE010: Model(name: "Ninjutso Sora V3", asksOnline: false),
        0xEB01: Model(name: "Ninjutso Ten / Ten Air", asksOnline: true),
        0xE020: Model(name: "Ninjutso Ten / Ten Air", asksOnline: true),
    ]
    static let reportID: UInt8 = 0x06

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x093A && Self.models[info.productID] != nil
            && info.usagePage == 0xFF01 && info.maxFeatureReportSize >= 9
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        let length = max(info.maxFeatureReportSize, 16)
        if model.asksOnline, query(channel, command: 0x13, length: length) != 1 { return nil }
        guard let level = query(channel, command: 0x12, length: length),
              Self.levelOK(level, asksOnline: model.asksOnline) else { return nil }
        let charging = query(channel, command: 0x11, length: length).flatMap { $0 <= 1 ? $0 == 1 : nil }
        return BatteryReading(percent: Int(level), charging: charging)
    }

    /// El Sora V3 informa 1…100 (0 = sin dato); el Ten confirma antes que está en línea y admite 0.
    static func levelOK(_ level: UInt8, asksOnline: Bool) -> Bool {
        level <= 100 && (asksOnline || level > 0)
    }

    private func query(_ channel: HIDChannel, command: UInt8, length: Int) -> UInt8? {
        guard channel.setFeature(reportID: Self.reportID, Self.makeRequest(command: command, length: length)) else { return nil }
        for _ in 0..<4 {
            usleep(40_000)
            if let r = channel.getFeature(reportID: Self.reportID, length: length),
               let value = Self.parseValue(r, command: command) { return value }
        }
        return nil
    }

    static func makeRequest(command: UInt8, length: Int = 16) -> [UInt8] {
        var request = [UInt8](repeating: 0, count: length)
        request[0] = reportID
        request[1] = command
        request[4] = 0x01
        return request
    }

    static func parseValue(_ r: [UInt8], command: UInt8) -> UInt8? {
        guard r.count >= 9, r[0] == reportID, r[1] == command else { return nil }
        return r[8]
    }
}

/// Ninjutso Sora V2 (1K `1915:AE1C`, cable `1915:AE11` receiver) y Sprime PM1 (receptores
/// `1915:AC1C` / `AD8C`, cables `AC11`…`AC13`): feature report `0x05` de 32 bytes en la colección
/// `0xFFA0` / `0x0001`.
///
/// Documentado por el web app de NinjaForce (`readState`), Fan4Metal/Sora_tray y
/// ferloom/Wireless-Device-Battery-Monitor (GPL-3.0, solo hechos, `ninjutso.rs`, probado en el cable):
/// - Petición `05 15 00 00 01 00…`.
/// - Respuesta `05 15 … <nivel>@9 <cargando>@10 <llena>@11 <en línea>@12`. Nivel `0` = 100 %
///   (así lo lee NinjaForce). Por el receptor, `en línea = 0` es un mouse dormido; por cable
///   siempre vale 0.
struct NinjutsoSoraV2Driver: BatteryDriver {
    let id = "ninjutso-sora-v2"
    let displayName = "Ninjutso Sora V2 / Sprime (Nordic)"
    let brand = "Ninjutso"
    let status = DriverStatus.experimental

    static let vendorID = 0x1915
    static let models: [Int: (name: String, cable: Bool)] = [
        0xAE1C: ("Ninjutso Sora V2", false), 0xAE11: ("Ninjutso Sora V2", true),
        0xAC1C: ("Sprime PM1", false), 0xAD8C: ("Sprime PM1", false),
        0xAC11: ("Sprime PM1", true), 0xAC12: ("Sprime PM1", true), 0xAC13: ("Sprime PM1", true),
    ]
    static let reportID: UInt8 = 0x05
    static let length = 32

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && Self.models[info.productID] != nil
            && info.usagePage == 0xFFA0 && info.usage == 0x0001 && info.maxFeatureReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: Self.length)
        request[0] = Self.reportID
        request[1] = 0x15
        request[4] = 0x01
        for attempt in 0..<4 {
            if attempt > 0 { usleep(90_000) }
            guard channel.setFeature(reportID: Self.reportID, request) else { return nil }
            usleep(15_000)
            if let r = channel.getFeature(reportID: Self.reportID, length: Self.length),
               let reading = Self.parse(r, cable: model.cable) {
                return reading
            }
        }
        return nil
    }

    static func parse(_ r: [UInt8], cable: Bool) -> BatteryReading? {
        guard r.count >= 13, r[0] == reportID, r[1] == 0x15, r[9] <= 100 else { return nil }
        if !cable && r[12] == 0 { return nil }  // dormido o fuera de alcance
        let percent = r[9] == 0 ? 100 : Int(r[9])
        return BatteryReading(percent: percent, charging: r[10] != 0 || (cable && r[11] == 0))
    }
}
