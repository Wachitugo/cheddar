import Foundation

/// Recorre el registro con colecciones simuladas y devuelve las que reclaman dos o más drivers
/// específicos. Los PIDs candidatos se sacan de todas las constantes `0xXXXX` de los drivers,
/// cruzadas con los VIDs que usan y con las colecciones vendor típicas.
func registryOverlaps() -> (overlaps: [String], covered: Int) {
    // Respaldos genéricos: ceden ante cualquier driver específico por prioridad, no cuentan.
    let fallbacks: Set<String> = [CompxDriver.generic.id, GenericHIDBatteryDriver().id]
    // Solapamientos intencionales: "VID:PID" → motivo.
    let intentional: [String: String] = [:]

    let dir = "Sources/Cheddar/Drivers"
    let files = (try? FileManager.default.contentsOfDirectory(atPath: dir)) ?? []
    var hexes = Set<Int>()
    let regex = try! NSRegularExpression(pattern: "0x([0-9A-Fa-f]{4})\\b")
    for file in files where file.hasSuffix(".swift") {
        guard let text = try? String(contentsOfFile: "\(dir)/\(file)", encoding: .utf8) else { continue }
        let range = NSRange(text.startIndex..., in: text)
        for m in regex.matches(in: text, range: range) {
            if let r = Range(m.range(at: 1), in: text), let v = Int(text[r], radix: 16) { hexes.insert(v) }
        }
    }
    let vendorIDs = [0x046A, 0x046D, 0x03F0, 0x0951, 0x093A, 0x1038, 0x1532, 0x1915, 0x1B1C, 0x1D57, 0x248A, 0x249A,
                     0x258A, 0x25A7, 0x260D, 0x3057, 0x3151, 0x3299, 0x33E4, 0x3367, 0x3434, 0x3554, 0x35BB, 0x361D,
                     0x363C, 0x3662, 0x36A7, 0x3710, 0x3738, 0x373B, 0x373E, 0x3770, 0x379A, 0x391D, 0x04A5,
                     0xA8A4, 0xA8A5, 0x0C45, 0x05AC]
    let collections: [(Int, Int)] = [0x0001, 0x000A, 0x008C, 0x00FF, 0xFF00, 0xFF01, 0xFF02, 0xFF05, 0xFF0A, 0xFF1C,
                                     0xFF43, 0xFFA0, 0xFFC0, 0xFFFF].flatMap { page in [0, 1, 2, 0x10, 0x302].map { (page, $0) } }
    let drivers = DriverRegistry.all.filter { !fallbacks.contains($0.id) }
    var found: [String] = []
    var covered = Set<String>()
    for vid in vendorIDs {
        for pid in hexes.sorted() {
            for (page, usage) in collections {
                let info = HIDDeviceInfo(vendorID: vid, productID: pid, usagePage: page, usage: usage, product: "2.4G 8K Mouse",
                                         maxInputReportSize: 65, maxOutputReportSize: 65, maxFeatureReportSize: 65)
                let matching = drivers.filter { $0.matches(info) }
                let key = String(format: "%04X:%04X", vid, pid)
                if !matching.isEmpty { covered.insert(key) }
                guard matching.count > 1 else { continue }
                if intentional[key] != nil { continue }
                found.append(String(format: "%@ %04X:%04X → ", key, page, usage) + matching.map(\.id).joined(separator: ", "))
            }
        }
    }
    return (found, covered.count)
}
