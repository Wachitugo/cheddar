import Foundation

/// AJAZZ AJ159P / AJ159 Pro con receptor XCTECH (`249A:5C2F`).
///
/// Protocolo documentado por Ajazz-AJ159P-Linux: en la interfaz vendor se envía el output
/// report de 33 bytes `00 10 00 …` (query "device info"); la respuesta es un input report
/// `10 00 01 len <devId×4> … <bat@13>`. El receptor además empuja frames `C0 <link> <pct>`
/// (solo cuentan si `link != 0`; `C0 00` es eco de comandos).
struct AjazzXctechDriver: BatteryDriver {
    let id = "ajazz-xctech"
    let displayName = "AJAZZ AJ159P (receptor XCTECH)"
    let brand = "AJAZZ"
    let status = DriverStatus.experimental

    static let queryDeviceInfo: UInt8 = 0x10

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x249A && info.productID == 0x5C2F && info.isVendorDefined
            && info.maxOutputReportSize >= 32
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        return channel.listen(timeout: 1.5, send: {
            var query = [UInt8](repeating: 0, count: 32)
            query[0] = Self.queryDeviceInfo
            channel.setOutput(reportID: 0, query)
        }, accept: Self.parse)
    }

    static func parse(_ raw: [UInt8]) -> BatteryReading? {
        // macOS puede anteponer el report-id 0; se normaliza a "sin report-id".
        let frame = (raw.count == 33 && raw.first == 0) ? Array(raw.dropFirst()) : raw
        if frame.count >= 14, frame[0] == queryDeviceInfo, frame[2] == 0x01, (1...100).contains(frame[13]) {
            let model = String(bytes: frame[4..<8], encoding: .ascii)?.trimmingCharacters(in: .controlCharacters)
            return BatteryReading(percent: Int(frame[13]), charging: nil,
                                  deviceName: model.map { "AJAZZ \($0)" })
        }
        if frame.count >= 3, frame[0] == 0xC0, frame[1] != 0, (1...100).contains(frame[2]) {
            return BatteryReading(percent: Int(frame[2]), charging: nil)
        }
        return nil
    }
}
