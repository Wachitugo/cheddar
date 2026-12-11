import Foundation

/// CHERRY MX 3.0S Wireless (VID `0x046A`): receptor `00EA`, cable `00E3`.
///
/// Protocolo de B1Chat/BatteryWatch (MIT, verificado en un MX 3.0S por el receptor), vía
/// HaloBattery (MIT, `providers/cherry.py`). Colección `0xFF1C` / `0x0092`, 64 bytes:
/// - Petición: output report `04`, `04 <suma16 LE de los bytes 3…63> 1A 03 00 00 55 00…`.
/// - Respuesta: report `04` con tipo `1A` en el byte 3; byte 8 nivel, byte 9 ≠ 0 con USB.
struct CherryDriver: BatteryDriver {
    let id = "cherry-mx30s"
    let displayName = "CHERRY MX 3.0S Wireless"
    let brand = "CHERRY"
    let status = DriverStatus.experimental

    static let reportID: UInt8 = 0x04
    static let length = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x046A && [0x00EA, 0x00E3].contains(info.productID)
            && info.usagePage == 0xFF1C && info.usage == 0x0092 && info.maxOutputReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { "CHERRY MX 3.0S Wireless" }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let request = Self.makeRequest()
        for _ in 0..<2 {
            if let reading: BatteryReading = channel.listen(timeout: 0.4, reportID: Self.reportID,
                                                            send: { channel.setOutput(reportID: Self.reportID, request) },
                                                            accept: Self.parse) {
                return reading
            }
        }
        return nil
    }

    static func makeRequest() -> [UInt8] {
        var f = [UInt8](repeating: 0, count: length)
        f[0] = reportID
        f[3] = 0x1A
        f[4] = 0x03
        f[7] = 0x55
        let total = f[3...].reduce(0) { $0 + Int($1) } & 0xFFFF
        f[1] = UInt8(total & 0xFF)
        f[2] = UInt8(total >> 8)
        return f
    }

    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 10, r[0] == reportID, r[3] == 0x1A, r[8] <= 100 else { return nil }
        return BatteryReading(percent: Int(r[8]), charging: r[9] != 0)
    }
}
