import Foundation

/// Lector mínimo de report descriptors (solo items cortos) para validar fixtures reales:
/// top-level collections y los report IDs de entrada de cada una.
enum HIDDescriptorFixture {
    struct Collection { let page: Int; let usage: Int; var inputReportIDs: Set<Int> }

    static func load(_ path: String) -> [UInt8]? {
        guard let text = try? String(contentsOfFile: path, encoding: .utf8) else { return nil }
        let hex = text.split(separator: "\n").filter { !$0.hasPrefix("#") }.joined().filter(\.isHexDigit)
        var bytes: [UInt8] = []
        var index = hex.startIndex
        while index < hex.endIndex {
            let next = hex.index(index, offsetBy: 2)
            guard let byte = UInt8(hex[index..<next], radix: 16) else { return nil }
            bytes.append(byte)
            index = next
        }
        return bytes
    }

    static func topLevelCollections(_ d: [UInt8]) -> [Collection] {
        var result: [Collection] = []
        var page = 0, usage = 0, reportID = 0, depth = 0, i = 0
        while i < d.count {
            let prefix = d[i]
            let size = [0, 1, 2, 4][Int(prefix & 0x03)]
            guard i + size < d.count else { break }
            let value = d[(i + 1)..<(i + 1 + size)].reversed().reduce(0) { $0 << 8 | Int($1) }
            switch prefix & 0xFC {
            case 0x04: page = value
            case 0x08: usage = value
            case 0x84: reportID = value
            case 0xA0:
                if depth == 0 { result.append(Collection(page: page, usage: usage, inputReportIDs: [])) }
                depth += 1
            case 0xC0: depth -= 1
            case 0x80: if depth > 0, !result.isEmpty { result[result.count - 1].inputReportIDs.insert(reportID) }
            default: break
            }
            i += 1 + size
        }
        return result
    }
}
