import Foundation

/// HyperX (VID `0x03F0`, HP) — dos protocolos, ambos en la colección vendor `0xFF00`
/// con reports de 64 bytes:
///
/// - **Pulsefire Haste Wireless** (`03F0:028E` receptor, `03F0:048E` cable), documentado y
///   verificado en macOS por okms/haste-control (MIT): output sin ID `51 00…`; la respuesta
///   `51 00 00 09 <nivel> <carga> …` llega como input report. `<carga>`: 0 descargando,
///   1 cargando, 2 llena. Una respuesta `51 … 02 EC AC` significa "sin datos" (mouse dormido).
/// - **Pulsefire Haste 2 Wireless** (`03F0:0D97`, `03F0:0F98`), **Haste 2 Mini** (`0DA0`),
///   **Haste 2 Core Wireless** (`0AB5`) y **Pulsefire Saga Pro** (`06BF`), protocolo NGENUITY
///   documentado por HaloBattery (MIT) a partir de PMarinov1994/ngenuity-linux-cli (MIT); los
///   PIDs extra, de ferloom/Wireless-Device-Battery-Monitor (GPL-3.0, solo hechos):
///   output con report ID `0x50` (`50 02 00…`), respuesta con ID `0x51`:
///   `51 02 <nivel> <estado> …` (estado 0 no carga, 1 cargando, 2 llena, 3/FF desconocido).
/// - **Pulsefire Dart** (receptor Kingston `0951:16E1`), consulta "heartbeat" documentada por
///   santeri3700/hyperx_pulsefire_dart_reverse_engineering (CC0): output sin ID `51`, respuesta
///   `51 00 00 03 <nivel> <carga>` (carga 1 = cargando).
struct HyperXDriver: BatteryDriver {
    let id = "hyperx"
    let displayName = "HyperX"
    let brand = "HyperX"
    let status = DriverStatus.experimental

    enum Kind { case haste, ngenuity, dart }

    static func key(_ vid: Int, _ pid: Int) -> Int { vid << 16 | pid }

    static let models: [Int: (name: String, proto: Kind)] = [
        key(0x03F0, 0x028E): ("HyperX Pulsefire Haste Wireless", .haste),
        key(0x03F0, 0x048E): ("HyperX Pulsefire Haste Wireless", .haste),
        key(0x03F0, 0x0D97): ("HyperX Pulsefire Haste 2 Wireless", .ngenuity),
        key(0x03F0, 0x0F98): ("HyperX Pulsefire Haste 2 Wireless", .ngenuity),
        key(0x03F0, 0x0DA0): ("HyperX Pulsefire Haste 2 Mini", .ngenuity),
        key(0x03F0, 0x0AB5): ("HyperX Pulsefire Haste 2 Core Wireless", .ngenuity),
        key(0x03F0, 0x06BF): ("HyperX Pulsefire Saga Pro", .ngenuity),
        key(0x0951, 0x16E1): ("HyperX Pulsefire Dart", .dart),
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        Self.models[Self.key(info.vendorID, info.productID)] != nil
            && info.usagePage == 0xFF00 && info.maxOutputReportSize > 0
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[Self.key(info.vendorID, info.productID)]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[Self.key(info.vendorID, info.productID)],
              let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: max(info.maxOutputReportSize, 64))
        switch model.proto {
        case .haste:
            request[0] = 0x51
            return channel.listen(timeout: 0.8, send: { channel.setOutput(reportID: 0, request) },
                                  accept: Self.parseHaste)
        case .dart:
            var dart = [UInt8](repeating: 0, count: max(info.maxOutputReportSize, 2))
            dart[0] = 0x51
            return channel.listen(timeout: 1.0, send: { channel.setOutput(reportID: 0, dart) },
                                  accept: Self.parseDart)
        case .ngenuity:
            request[0] = 0x50
            request[1] = 0x02
            return channel.listen(timeout: 0.8, send: { channel.setOutput(reportID: 0x50, request) },
                                  accept: Self.parseNgenuity)
        }
    }

    static func parseHaste(_ raw: [UInt8]) -> BatteryReading? {
        let r = raw.first == 0 && raw.count > 6 && raw[1] == 0x51 ? Array(raw.dropFirst()) : raw
        guard r.count >= 6, r[0] == 0x51 else { return nil }
        if r[3] == 0x02 && r[4] == 0xEC { return nil }  // "sin datos": mouse dormido
        guard (1...100).contains(r[4]) else { return nil }
        return BatteryReading(percent: Int(r[4]), charging: r[5] <= 2 ? r[5] != 0 : nil)
    }

    static func parseDart(_ raw: [UInt8]) -> BatteryReading? {
        let r = raw.first == 0 && raw.count > 6 && raw[1] == 0x51 ? Array(raw.dropFirst()) : raw
        guard r.count >= 6, r[0] == 0x51, Array(r[1...3]) == [0x00, 0x00, 0x03], r[4] <= 100 else { return nil }
        return BatteryReading(percent: Int(r[4]), charging: r[5] == 1)
    }

    static func parseNgenuity(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 4, r[0] == 0x51, r[1] == 0x02, r[2] <= 100 else { return nil }
        let charging: Bool? = switch r[3] { case 0: false; case 1, 2: true; default: nil }
        return BatteryReading(percent: Int(r[2]), charging: charging)
    }
}
