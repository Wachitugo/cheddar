import Foundation

/// Keychron M5 por cable (`3434:D048`) y receptores Ultra-Link 8K (`3434:D028`) / Link-KM
/// (`3434:D026`), colección vendor `FFC1:0001`.
///
/// Protocolo de csutcliff/keychron-battery-dkms, descrito en HaloBattery `providers/keychron.py`
/// (MIT). Reimplementado desde la descripción:
/// - Petición `b3 06 00…` (report `0xB3`, comando `0x06` = estado, 64 bytes) como feature report;
///   si el receptor lo rechaza, el mismo frame como output report.
/// - Respuesta input report `b4 06 …`: byte 20 = nivel (bits 0-6) + cargando (bit 7).
struct KeychronDriver: BatteryDriver {
    let id = "keychron"
    let displayName = "Keychron (Ultra-Link)"
    let brand = "Keychron"
    let status = DriverStatus.experimental

    static let vendorID = 0x3434
    static let models: [Int: String] = [
        0xD048: "Keychron M5", 0xD028: "Keychron (receptor Ultra-Link 8K)", 0xD026: "Keychron (receptor Link-KM)",
    ]
    static let reportLength = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && Self.models[info.productID] != nil
            && info.usagePage == 0xFFC1 && info.usage == 0x0001
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let request = Self.request()
        for attempt in 0..<3 {
            if attempt > 0 { usleep(100_000) }
            let reading = channel.listen(timeout: 0.5, send: {
                if !channel.setFeature(reportID: 0xB3, request) {
                    channel.setOutput(reportID: 0xB3, request)
                }
            }, accept: Self.parse)
            if let reading { return reading }
        }
        return nil
    }

    static func request() -> [UInt8] {
        var frame = [UInt8](repeating: 0, count: reportLength)
        frame[0] = 0xB3
        frame[1] = 0x06
        return frame
    }

    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count > 20, r[0] == 0xB4, r[1] == 0x06 else { return nil }
        let level = Int(r[20] & 0x7F)
        guard level <= 100 else { return nil }
        return BatteryReading(percent: level, charging: r[20] & 0x80 != 0)
    }
}
