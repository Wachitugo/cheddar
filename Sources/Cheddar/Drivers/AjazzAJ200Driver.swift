import Foundation

/// AJAZZ AJ200 / AJ200P "NL AI" en sus receptores 2.4 GHz (VID `0x363C`).
///
/// Protocolo documentado por OpenMouse-Project/mouse-protocol (AGPL-3.0, solo hechos,
/// `docs/ajazz-aj200p.md`, probado en el receptor `ED1C`) vía ferloom/Wireless-Device-Battery-Monitor
/// (GPL-3.0, solo hechos, `ajazz_aj200p.rs`). Colección `0xFFA0` / `0x0002`, reports de 128 bytes:
/// - Petición: output report `0B` con `13 00` (leer identidad y batería).
/// - Respuesta: `0A|0B 13 <len ≥ 18> 00 <payload>`; payload[13] = 1 cargando, payload[14] = nivel,
///   payload[16] = 1 inalámbrico (los bytes 17, 18 y 20 del report).
struct AjazzAJ200Driver: BatteryDriver {
    let id = "ajazz-aj200"
    let displayName = "AJAZZ AJ200 / AJ200P"
    let brand = "AJAZZ"
    let status = DriverStatus.experimental

    static let vendorID = 0x363C
    static let receivers: Set<Int> = [0xED00, 0xED05, 0xED08, 0xED0A, 0xED0C, 0xED1C, 0xED1E, 0xED26,
                                      0xFC08, 0xFC0A, 0xFC0C, 0xFC1C, 0xFC1E, 0xFC26]
    static let length = 128

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && Self.receivers.contains(info.productID)
            && info.usagePage == 0xFFA0 && info.usage == 0x0002 && info.maxOutputReportSize >= 3
    }

    func modelName(for info: HIDDeviceInfo) -> String? { "AJAZZ AJ200 / AJ200P" }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: max(min(info.maxOutputReportSize, Self.length), 3))
        request[0...2] = [0x0B, 0x13, 0x00]
        return channel.listen(timeout: 0.8, send: { channel.setOutput(reportID: 0x0B, request) }, accept: Self.parse)
    }

    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 21, r[0] == 0x0A || r[0] == 0x0B, r[1] == 0x13, r[2] >= 18, r[3] == 0,
              (1...100).contains(r[18]) else { return nil }
        return BatteryReading(percent: Int(r[18]), charging: r[17] == 1 && r[20] != 1)
    }
}
