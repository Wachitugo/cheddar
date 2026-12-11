import Foundation

/// Darmoshark con chip Nordic: N5 (receptor "1K NRF Receiver" `1915:0723`, cable `1915:073C`) y
/// M3 PRO (receptores `1915:0723` / `0725` / `0734`, cable `1915:072D`).
///
/// Documentado por ayasaki-exs/darmoshark-battery y OpenLogi (descrito en su PROTOCOL.md) y
/// confirmado en hardware por HaloBattery (MIT); reimplementado desde la descripción:
/// - Output sin ID de 64 bytes en la colección `0xFF0A`/`0x0001`:
///   `<tipo> 00 81 01 <ceros…> <checksum>`, tipo `0x41` por el receptor (bit 6 = 2.4 GHz)
///   o `0x01` por cable; el checksum hace que todo el report sume `0xA1`.
/// - Respuesta: `(r[0] & 0x3F) == 0x01 && r[3] == 0x01`. Formato v2 si `r[6..7] == 15 19`
///   (nivel en `r[11]`), si no nivel en `r[6]`.
/// - M3 PRO (ferloom/Wireless-Device-Battery-Monitor, GPL-3.0, solo hechos, `darmoshark_m3pro.rs`):
///   respuesta `<op> 00 8C 01 00 <carga> <nivel> …`; cualquier `<carga>` distinto de 0 = cargando.
struct DarmosharkDriver: BatteryDriver {
    let id = "darmoshark-nordic"
    let displayName = "Darmoshark (Nordic receiver)"
    let brand = "Darmoshark"
    let status = DriverStatus.experimental

    static let receiverPIDs: Set<Int> = [0x0723, 0x0725, 0x0734]
    static let cablePIDs: Set<Int> = [0x073C, 0x072D]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x1915 && Self.receiverPIDs.union(Self.cablePIDs).contains(info.productID)
            && info.usagePage == 0xFF0A && info.usage == 0x0001 && info.maxOutputReportSize >= 64
    }

    func modelName(for info: HIDDeviceInfo) -> String? {
        [0x0725, 0x0734, 0x072D].contains(info.productID) ? "Darmoshark M3 PRO" : "Darmoshark"
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let request = Self.makeRequest(wireless: Self.receiverPIDs.contains(info.productID))
        return channel.listen(timeout: 0.8, send: { channel.setOutput(reportID: 0, request) }, accept: Self.parse)
    }

    static func makeRequest(wireless: Bool) -> [UInt8] {
        var r = [UInt8](repeating: 0, count: 64)
        r[0] = wireless ? 0x41 : 0x01
        r[2] = 0x81
        r[3] = 0x01
        r[63] = UInt8(truncatingIfNeeded: 0xA1 - r[0..<63].reduce(0) { $0 + Int($1) })
        return r
    }

    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 12, r[0] & 0x3F == 0x01, r[3] == 0x01 else { return nil }
        let level = (r[6] == 0x15 && r[7] == 0x19) ? r[11] : r[6]
        guard (1...100).contains(level) else { return nil }
        let charging: Bool? = r[2] == 0x8C ? r[5] != 0 : nil
        return BatteryReading(percent: Int(level), charging: charging)
    }
}
