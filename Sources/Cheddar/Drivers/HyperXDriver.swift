import Foundation

/// HyperX (VID `0x03F0`, HP) — dos protocolos, ambos en la colección vendor `0xFF00`
/// con reports de 64 bytes:
///
/// - **Pulsefire Haste Wireless** (`03F0:028E` receptor, `03F0:048E` cable), documentado y
///   verificado en macOS por okms/haste-control (MIT): output sin ID `51 00…`; la respuesta
///   `51 00 00 09 <nivel> <carga> …` llega como input report. `<carga>`: 0 descargando,
///   1 cargando, 2 llena. Una respuesta `51 … 02 EC AC` significa "sin datos" (mouse dormido).
/// - **Pulsefire Haste 2 Wireless** (`03F0:0D97`, `03F0:0F98`), protocolo NGENUITY
///   documentado por HaloBattery (MIT) a partir de PMarinov1994/ngenuity-linux-cli:
///   output con report ID `0x50` (`50 02 00…`), respuesta con ID `0x51`:
///   `51 02 <nivel> <estado> …` (estado 0 no carga, 1 cargando, 2 llena, 3/FF desconocido).
struct HyperXDriver: BatteryDriver {
    let id = "hyperx"
    let displayName = "HyperX"
    let brand = "HyperX"
    let status = DriverStatus.experimental

    enum Kind { case haste, ngenuity }

    static let models: [Int: (name: String, proto: Kind)] = [
        0x028E: ("HyperX Pulsefire Haste Wireless", .haste),
        0x048E: ("HyperX Pulsefire Haste Wireless", .haste),
        0x0D97: ("HyperX Pulsefire Haste 2 Wireless", .ngenuity),
        0x0F98: ("HyperX Pulsefire Haste 2 Wireless", .ngenuity),
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x03F0 && Self.models[info.productID] != nil
            && info.usagePage == 0xFF00 && info.maxOutputReportSize > 0
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: max(info.maxOutputReportSize, 64))
        switch model.proto {
        case .haste:
            request[0] = 0x51
            return channel.listen(timeout: 0.8, send: { channel.setOutput(reportID: 0, request) },
                                  accept: Self.parseHaste)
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

    static func parseNgenuity(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 4, r[0] == 0x51, r[1] == 0x02, r[2] <= 100 else { return nil }
        let charging: Bool? = switch r[3] { case 0: false; case 1, 2: true; default: nil }
        return BatteryReading(percent: Int(r[2]), charging: charging)
    }
}
