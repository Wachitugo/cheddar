import Foundation

/// Pulsar X2 V3 Mini (receptor 8K `3710:5403`, cable `3710:3402`), con el protocolo de feature
/// reports Sonix de 64 bytes.
///
/// Documentado por jonkristian/pulsar-x3-python y HaloBattery (MIT, `providers/pulsar.py`,
/// issue #213); reimplementado desde la descripción:
/// - SET_FEATURE report 0, 64 bytes: `00 08 81 01 00…` con la suma de los bytes 0…61 en 16 bits
///   little-endian en los bytes 62–63.
/// - GET_FEATURE report 0 a los ~50 ms: la respuesta repite `08 81 01` en los bytes 1–3 y trae
///   el nivel en el byte 6.
struct PulsarSonixDriver: BatteryDriver {
    let id = "pulsar-sonix"
    let displayName = "Pulsar X2 V3 (Sonix)"
    let brand = "Pulsar"
    let status = DriverStatus.experimental

    static let vendorID = 0x3710
    static let models: [Int: String] = [0x5403: "Pulsar X2 V3 Mini", 0x3402: "Pulsar X2 V3 Mini"]
    static let command: [UInt8] = [0x08, 0x81, 0x01]
    static let length = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && Self.models[info.productID] != nil
            && info.isVendorDefined && info.maxFeatureReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for _ in 0..<2 {
            guard channel.setFeature(reportID: 0, Self.makeRequest()) else { return nil }
            usleep(50_000)
            if let r = channel.getFeature(reportID: 0, length: Self.length), let reading = Self.parse(r) {
                return BatteryReading(percent: reading, charging: nil)
            }
            usleep(100_000)
        }
        return nil
    }

    static func makeRequest() -> [UInt8] {
        var wire = [UInt8](repeating: 0, count: length)
        wire.replaceSubrange(1...3, with: command)
        let sum = wire[0..<62].reduce(0) { $0 + Int($1) } & 0xFFFF
        wire[62] = UInt8(sum & 0xFF)
        wire[63] = UInt8(sum >> 8)
        return wire
    }

    /// Nivel 0…100 de una respuesta (sin report ID delante; se tolera uno `00` extra).
    static func parse(_ raw: [UInt8]) -> Int? {
        let r = raw.count == length + 1 && raw[0] == 0 ? Array(raw.dropFirst()) : raw
        guard r.count > 6, Array(r[1...3]) == command, r[6] <= 100 else { return nil }
        return Int(r[6])
    }
}
