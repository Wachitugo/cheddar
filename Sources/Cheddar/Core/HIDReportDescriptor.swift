import Foundation

/// Lector de report descriptors HID (solo items cortos, que son los que usan mouses y teclados),
/// suficiente para encontrar los campos de batería estándar y saber dónde están en cada report.
///
/// Es puro (sin IOKit) para poder probarlo con descriptores de ejemplo.
enum HIDReportDescriptor {
    enum ReportType: Int { case input, output, feature }

    /// Un campo variable de un report: página/uso, report ID y posición en bits (sin contar el byte del ID).
    struct Field: Equatable {
        let type: ReportType
        let reportID: Int
        let usagePage: Int
        let usage: Int
        let bitOffset: Int
        let bitSize: Int
        let logicalMin: Int
        let logicalMax: Int

        /// Extrae el valor de un report tal como lo entrega IOKit/Windows (con el ID en el byte 0 si `reportID != 0`).
        func value(in report: [UInt8]) -> Int? {
            let start = (reportID != 0 ? 8 : 0) + bitOffset
            guard bitSize > 0, bitSize <= 32, start + bitSize <= report.count * 8 else { return nil }
            if reportID != 0, report.first.map(Int.init) != reportID { return nil }
            var raw = 0
            for bit in 0..<bitSize {
                let index = start + bit
                if report[index / 8] & (1 << UInt8(index % 8)) != 0 { raw |= 1 << bit }
            }
            // Con mínimo lógico negativo el campo es con signo.
            if logicalMin < 0, bitSize < 32, raw & (1 << (bitSize - 1)) != 0 { raw -= 1 << bitSize }
            return raw
        }
    }

    /// Todos los campos variables (no constantes) de Input y Feature, más los bytes de cada report.
    struct Parsed {
        var fields: [Field] = []
        /// Bits de datos por (tipo, report ID), sin el byte del ID.
        var reportBits: [String: Int] = [:]

        /// Largo en bytes del report, contando el byte del ID si lo hay.
        func reportLength(type: ReportType, reportID: Int) -> Int {
            let bits = reportBits["\(type.rawValue):\(reportID)"] ?? 0
            return (bits + 7) / 8 + (reportID != 0 ? 1 : 0)
        }
    }

    static func parse(_ d: [UInt8]) -> Parsed {
        struct Globals { var page = 0, logicalMin = 0, logicalMax = 0, logicalMaxRaw = 0, reportSize = 0, reportCount = 0, reportID = 0 }
        var g = Globals()
        var stack: [Globals] = []
        var usages: [Int] = []            // usages completos (página << 16 | uso)
        var usageMin: Int?, usageMax: Int?
        var result = Parsed()
        var i = 0

        func full(_ value: Int, size: Int) -> Int { size == 4 ? value : (g.page << 16 | value) }

        while i < d.count {
            let prefix = d[i]
            if prefix == 0xFE { // item largo: se salta
                guard i + 2 < d.count else { break }
                i += 3 + Int(d[i + 1]); continue
            }
            let size = [0, 1, 2, 4][Int(prefix & 0x03)]
            guard i + size < d.count else { break }
            let bytes = Array(d[(i + 1)..<(i + 1 + size)])
            let unsigned = bytes.reversed().reduce(0) { $0 << 8 | Int($1) }
            let signed: Int = {
                guard size > 0, let last = bytes.last, last & 0x80 != 0 else { return unsigned }
                return unsigned - (1 << (8 * size))
            }()
            switch prefix & 0xFC {
            // Globales
            case 0x04: g.page = unsigned
            case 0x14: g.logicalMin = signed
            case 0x24: g.logicalMax = signed; g.logicalMaxRaw = unsigned
            case 0x74: g.reportSize = unsigned
            case 0x94: g.reportCount = unsigned
            case 0x84: g.reportID = unsigned
            case 0xA4: stack.append(g)
            case 0xB4: if let top = stack.popLast() { g = top }
            // Locales
            case 0x08: usages.append(full(unsigned, size: size))
            case 0x18: usageMin = full(unsigned, size: size)
            case 0x28: usageMax = full(unsigned, size: size)
            // Main
            case 0x80, 0x90, 0xB0:
                let type: ReportType = prefix & 0xFC == 0x80 ? .input : prefix & 0xFC == 0x90 ? .output : .feature
                let key = "\(type.rawValue):\(g.reportID)"
                let offset = result.reportBits[key] ?? 0
                let constant = unsigned & 0x01 != 0
                let variable = unsigned & 0x02 != 0
                if !constant, variable, type != .output {
                    // Un mínimo lógico ≥ 0 con máximo "negativo" es un error común (0xFF en 1 byte): se lee sin signo.
                    var maxValue = g.logicalMax
                    if g.logicalMin >= 0, maxValue < g.logicalMin { maxValue = g.logicalMaxRaw }
                    for index in 0..<g.reportCount {
                        let usage: Int?
                        if index < usages.count { usage = usages[index] }
                        else if let lo = usageMin, let hi = usageMax, lo + index - usages.count <= hi { usage = lo + index - usages.count }
                        else { usage = usages.last }
                        guard let usage else { continue }
                        result.fields.append(Field(type: type, reportID: g.reportID, usagePage: usage >> 16 & 0xFFFF,
                                                   usage: usage & 0xFFFF, bitOffset: offset + index * g.reportSize,
                                                   bitSize: g.reportSize, logicalMin: g.logicalMin, logicalMax: maxValue))
                    }
                }
                result.reportBits[key] = offset + g.reportSize * g.reportCount
                usages.removeAll(); usageMin = nil; usageMax = nil
            case 0xA0, 0xC0:
                usages.removeAll(); usageMin = nil; usageMax = nil
            default: break
            }
            i += 1 + size
        }
        return result
    }
}

/// Campos de batería estándar de HID: Battery Strength (Generic Device Controls `0x06:0x20`) y, del
/// Battery System `0x85`, AbsoluteStateOfCharge `0x65`, RemainingCapacity `0x66` y Charging `0x44`.
struct HIDBatteryFields: Equatable {
    let level: HIDReportDescriptor.Field
    let charging: HIDReportDescriptor.Field?

    /// Orden de preferencia de los campos de nivel.
    static let levelUsages: [(page: Int, usage: Int)] = [(0x06, 0x20), (0x85, 0x65), (0x85, 0x66)]

    static func find(in parsed: HIDReportDescriptor.Parsed) -> HIDBatteryFields? {
        for wanted in levelUsages {
            // Feature primero (se puede pedir con GET_REPORT sin esperar a que el dispositivo lo envíe).
            let candidates = parsed.fields.filter { $0.usagePage == wanted.page && $0.usage == wanted.usage && $0.logicalMax > $0.logicalMin }
            guard let level = candidates.first(where: { $0.type == .feature }) ?? candidates.first else { continue }
            let charging = parsed.fields.first {
                $0.usagePage == 0x85 && $0.usage == 0x44 && $0.type == level.type && $0.reportID == level.reportID
            }
            return HIDBatteryFields(level: level, charging: charging)
        }
        return nil
    }

    static func find(in descriptor: [UInt8]) -> HIDBatteryFields? { find(in: HIDReportDescriptor.parse(descriptor)) }

    /// Lectura a partir de un report completo (con el ID en el byte 0 si lo hay).
    func reading(from report: [UInt8]) -> BatteryReading? {
        guard let raw = level.value(in: report) else { return nil }
        let percent: Int
        if level.logicalMin == 0, level.logicalMax == 100 {
            percent = raw
        } else {
            let span = level.logicalMax - level.logicalMin
            guard span > 0 else { return nil }
            percent = Int((Double(raw - level.logicalMin) * 100 / Double(span)).rounded())
        }
        guard (0...100).contains(percent) else { return nil }
        let isCharging = charging?.value(in: report).map { $0 != 0 }
        return BatteryReading(percent: percent, charging: isCharging)
    }
}
