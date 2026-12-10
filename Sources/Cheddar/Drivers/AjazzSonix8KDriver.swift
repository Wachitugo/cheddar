import Foundation

/// Receptores AJAZZ "2.4G 8K" con VID SONiX `0x3151` (AJ159 Pro, AJ159 APEX, AJ199…).
///
/// Consulta: `SET_FEATURE` id 0 con `[0xF7, 0…]` (64 bytes) en la colección `0xFFFF/0x02`,
/// esperar ~40 ms y `GET_FEATURE` id 0 → `00 00 <pct> …`. Ver docs/PROTOCOL.md.
/// Probado en hardware: AJ159 Pro con receptor `3151:402D`.
struct AjazzSonix8KDriver: BatteryDriver {
    let id = "ajazz-sonix-8k"
    let displayName = "AJAZZ (receptor 2.4G 8K)"
    let brand = "AJAZZ"
    let status = DriverStatus.verified

    /// PIDs de receptores/mouses documentados. El VID 0x3151 también lo usan teclados,
    /// por eso no se acepta cualquier PID: solo estos o un producto que diga "8K".
    static let knownProductIDs: Set<Int> = [0x402D, 0x5007, 0x5008, 0x4026, 0x4027]

    /// Modelos confirmados por PID del receptor.
    static let modelNames: [Int: String] = [0x402D: "AJAZZ AJ159 Pro", 0x5007: "AJAZZ AJ159 APEX"]

    func modelName(for info: HIDDeviceInfo) -> String? { Self.modelNames[info.productID] }

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x3151 && info.usagePage == 0xFFFF && info.usage == 0x02
            && (Self.knownProductIDs.contains(info.productID) || info.product.uppercased().contains("8K"))
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for _ in 0..<3 {
            var poll = [UInt8](repeating: 0, count: 64)
            poll[0] = 0xF7
            channel.setFeature(reportID: 0, poll)
            usleep(40_000)
            if let frame = channel.getFeature(reportID: 0, length: 64), let reading = Self.parse(frame) {
                return reading
            }
            usleep(150_000)
        }
        return nil
    }

    /// `00 00 <pct> b3 b4 b5 b6`. Un 0 significa "sin dato todavía", no 0 %.
    static func parse(_ frame: [UInt8]) -> BatteryReading? {
        guard frame.count >= 7, frame[0] == 0, frame[1] == 0, (1...100).contains(frame[2]) else { return nil }
        return BatteryReading(percent: Int(frame[2]), charging: nil)
    }
}
