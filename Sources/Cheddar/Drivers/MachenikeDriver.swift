import Foundation

/// Machenike L7 Arctic / L7 Mix (VID `0x248A`, compartido con AJAZZ): receptor `FF4C`, cable `FF4E`.
///
/// Protocolo de la app oficial del L7 Mix, documentado por HaloBattery (MIT,
/// `providers/machenike.py`). Colección `0x008C` / `0x0001`:
/// - SET_FEATURE `51 06` + ceros (21 bytes), y GET_FEATURE `0x51` hasta ~200 ms.
/// - Respuesta `51 06 … 8A 24 4E FF`@4–7, enlace en el byte 10 (bits 0–2: 0 cable / 1 receptor,
///   bit 3 conectado), nivel en el byte 11, carga en el byte 12.
/// Como el VID es compartido, solo se acepta si el producto se llama "L7".
struct MachenikeDriver: BatteryDriver {
    let id = "machenike-l7"
    let displayName = "Machenike L7"
    let brand = "Machenike"
    let status = DriverStatus.experimental

    static let receiverPID = 0xFF4C
    static let cablePID = 0xFF4E
    static let reportID: UInt8 = 0x51
    static let length = 21

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x248A && [Self.receiverPID, Self.cablePID].contains(info.productID)
            && info.usagePage == 0x008C && info.usage == 0x0001 && info.product.contains("L7")
    }

    func modelName(for info: HIDDeviceInfo) -> String? { "Machenike L7 Arctic / L7 Mix" }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: Self.length)
        request[0] = Self.reportID
        request[1] = 0x06
        guard channel.setFeature(reportID: Self.reportID, request) else { return nil }
        let cable = info.productID == Self.cablePID
        for _ in 0..<20 {
            usleep(10_000)
            if let r = channel.getFeature(reportID: Self.reportID, length: Self.length),
               let status = Self.parse(r, cable: cable) {
                return status.connected ? status.reading : nil
            }
        }
        return nil
    }

    static func parse(_ r: [UInt8], cable: Bool) -> (connected: Bool, reading: BatteryReading?)? {
        guard r.count == length, r[0] == reportID, r[1] == 0x06, Array(r[4...7]) == [0x8A, 0x24, 0x4E, 0xFF],
              Int(r[10] & 7) == (cable ? 0 : 1) else { return nil }
        guard cable || r[10] & 8 != 0 else { return (false, nil) }
        guard r[11] <= 100, r[12] <= 1 else { return nil }
        return (true, BatteryReading(percent: Int(r[11]), charging: r[12] == 1))
    }
}
