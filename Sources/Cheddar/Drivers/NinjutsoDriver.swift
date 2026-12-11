import Foundation

/// Ninjutso Sora V3 (receptor `093A:EB02`, cable `093A:E010`), protocolo NinjaForce WebHID.
///
/// Documentado por HaloBattery (MIT, probado en receptor y cable) a partir de los codecs de
/// OpenMouse-Project/mouse-protocol: feature report `0x06` en la colección `0xFF01`.
/// - Batería: `06 12 00 00 01 00…` → respuesta `06 12 00 00 01 00 01 00 <nivel>`.
/// - Carga:   `06 11 00 00 01 00…` → respuesta `06 11 00 00 01 00 01 00 <0/1>`.
struct NinjutsoDriver: BatteryDriver {
    let id = "ninjutso-sora-v3"
    let displayName = "Ninjutso (NinjaForce)"
    let brand = "Ninjutso"
    let status = DriverStatus.experimental

    static let productIDs: Set<Int> = [0xEB02, 0xE010]
    static let reportID: UInt8 = 0x06

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x093A && Self.productIDs.contains(info.productID)
            && info.usagePage == 0xFF01 && info.maxFeatureReportSize >= 9
    }

    func modelName(for info: HIDDeviceInfo) -> String? { "Ninjutso Sora V3" }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let length = max(info.maxFeatureReportSize, 16)
        guard let level = query(channel, command: 0x12, length: length), (0...100).contains(level) else { return nil }
        let charging = query(channel, command: 0x11, length: length).flatMap { $0 <= 1 ? $0 == 1 : nil }
        return BatteryReading(percent: Int(level), charging: charging)
    }

    private func query(_ channel: HIDChannel, command: UInt8, length: Int) -> UInt8? {
        var request = [UInt8](repeating: 0, count: length)
        request[0] = Self.reportID
        request[1] = command
        request[4] = 0x01
        guard channel.setFeature(reportID: Self.reportID, request) else { return nil }
        for _ in 0..<4 {
            usleep(40_000)
            if let r = channel.getFeature(reportID: Self.reportID, length: length),
               let value = Self.parseValue(r, command: command) { return value }
        }
        return nil
    }

    static func parseValue(_ r: [UInt8], command: UInt8) -> UInt8? {
        guard r.count >= 9, r[0] == reportID, r[1] == command else { return nil }
        return r[8]
    }
}
