import Foundation

/// Attack Shark (X11, X3, X6, R1, V3 Pro…) con receptor Xenta `1D57:FA60`, su variante
/// "KP 8K" `1D57:FA65` y el IO Nova SE por cable `1D57:2015`.
///
/// Protocolo pasivo documentado por Attack-Shark-Battery-KDE y attackshark-battery-windows
/// (ambos MIT): la colección de usage page `0x000A` empuja cada ~2 s un input report
/// `03 MM 40 ST NN` (MM = modelo, ST: 01 batería / 02 conectado / 03 cargando, NN = %).
/// No se envía nada al dispositivo. El X6/R1 (MM = 0x10) informa en decenas (0…10).
struct AttackSharkDriver: BatteryDriver {
    let id = "attack-shark-xenta"
    let displayName = "Attack Shark (receptor Xenta)"
    let brand = "Attack Shark"
    let status = DriverStatus.experimental

    static let productIDs: Set<Int> = [0xFA60, 0xFA65, 0x2015]
    static let modelNames: [UInt8: String] = [
        0x55: "Attack Shark X11", 0x4E: "Attack Shark X3 Max", 0xE5: "Attack Shark V3 Pro",
        0x24: "Attack Shark V6", 0x10: "Attack Shark X6 / R1",
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x1D57 && Self.productIDs.contains(info.productID) && info.usagePage == 0x000A
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // Se necesitan dos frames iguales seguidos: tras reconectar puede llegar un 100 % falso.
        var frames: [BatteryReading] = []
        let confirmed: BatteryReading? = channel.listen(timeout: 5.5) { raw in
            guard let reading = Self.parse(raw, productID: info.productID) else { return nil }
            frames.append(reading)
            return frames.count >= 2 && frames[frames.count - 2] == reading ? reading : nil
        }
        if let confirmed { return confirmed }
        guard let last = frames.last else { return nil }
        if frames.count == 1 && last.percent == 100 && last.charging == false { return nil }
        return last
    }

    static func parse(_ r: [UInt8], productID: Int) -> BatteryReading? {
        guard r.count >= 5, r[0] == 0x03, r[2] == 0x40 || r[2] == 0x41, r[3] <= 0x03, r[4] <= 100 else { return nil }
        let model = r[1]
        var percent = Int(r[4])
        if productID == 0xFA60, model == 0x10, percent <= 10 { percent *= 10 }
        guard percent > 0 else { return nil }
        return BatteryReading(percent: percent, charging: r[3] == 0x03, deviceName: modelNames[model])
    }
}
