import Foundation

/// MSI inalámbricos (VID `0x0DB0`), documentados por HaloBattery (MIT, `providers/msi.py`):
/// - **VERSA PRO WIRELESS** (`1FC6`), colección `0x00FF` / `0x0001`: output `0D B0 01 00 00 00 05`
///   + ceros (64 bytes); respuesta con `05` en el byte 6 (7 contando el report ID 0), nivel en el
///   8 y alimentación en el 9 (`01` con USB, `02` sin). Probado por quien lo reportó con HidSharp.
/// - **VERSA 300 ELITE** (`9E22`, `0xFF0D`/`0x00B0`) y **Clutch GM31** (`0D3C` receptor,
///   `0D3B` cable, `0xFF00`/`0x0001`): output `0F 20` + ceros; respuesta `0F 20 …` con el byte 14
///   = nivel (bits 0–6) y cargando (bit 7).
/// La petición `41 80` de MSI Center (control remoto) nunca se envía.
struct MSIDriver: BatteryDriver {
    let id = "msi"
    let displayName = "MSI (VERSA / Clutch)"
    let brand = "MSI"
    let status = DriverStatus.experimental

    enum Kind { case versaPro, query }
    static let models: [Int: (name: String, kind: Kind, page: Int, usage: Int)] = [
        0x1FC6: ("MSI VERSA PRO WIRELESS", .versaPro, 0x00FF, 0x0001),
        0x9E22: ("MSI VERSA 300 ELITE WIRELESS", .query, 0xFF0D, 0x00B0),
        0x0D3C: ("MSI Clutch GM31 Lightweight Wireless", .query, 0xFF00, 0x0001),
        0x0D3B: ("MSI Clutch GM31 Lightweight Wireless", .query, 0xFF00, 0x0001),
    ]
    static let length = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard info.vendorID == 0x0DB0, let model = Self.models[info.productID] else { return false }
        return info.usagePage == model.page && info.usage == model.usage && info.maxOutputReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: Self.length)
        switch model.kind {
        case .versaPro: request[0...6] = [0x0D, 0xB0, 0x01, 0x00, 0x00, 0x00, 0x05]
        case .query: request[0...1] = [0x0F, 0x20]
        }
        let parse: ([UInt8]) -> BatteryReading? = model.kind == .versaPro ? Self.parseVersaPro : Self.parseQuery
        return channel.listen(timeout: 1.0, send: { channel.setOutput(reportID: 0, request) }, accept: parse)
    }

    /// Respuesta de 64 bytes sin report ID (o 65 con el `00` delante).
    static func parseVersaPro(_ raw: [UInt8]) -> BatteryReading? {
        let r = raw.count == length ? [0] + raw : raw
        guard r.count >= 11, r[7] == 0x05, (1...100).contains(r[9]), r[10] == 0x01 || r[10] == 0x02 else { return nil }
        return BatteryReading(percent: Int(r[9]), charging: r[10] == 0x01)
    }

    static func parseQuery(_ raw: [UInt8]) -> BatteryReading? {
        let b = raw.count > 1 && raw[0] == 0 && raw[1] == 0x0F ? Array(raw.dropFirst()) : raw
        guard b.count >= 15, b[0] == 0x0F, b[1] == 0x20, b[14] & 0x7F <= 100 else { return nil }
        return BatteryReading(percent: Int(b[14] & 0x7F), charging: b[14] & 0x80 != 0)
    }
}
