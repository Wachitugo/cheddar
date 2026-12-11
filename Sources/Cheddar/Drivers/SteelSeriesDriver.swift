import Foundation

/// SteelSeries (VID `0x1038`): Aerox 3/5/9 Wireless, Prime (Mini) Wireless, Rival 3 Wireless
/// (Gen 1 y 2) y Rival 650 Wireless.
///
/// Protocolo tomado de flozz/rivalcfg (WTFPL) y confirmado por el plugin MIT
/// 3F3Feng/trafficmonitor-mousemonitor y por HaloBattery (MIT), reimplementado aquí:
/// - Colección vendor `0xFFC0`, output report sin ID de 64 bytes; la respuesta llega
///   como input report en la misma colección.
/// - Familia Aerox/Prime: comando `0x92` por cable, `0xD2` (= `0x92 | 0x40`) por el receptor.
///   Respuesta `<eco> <nivel>`: bit 7 = cargando, bits 0…6 = paso 1…21 (`(v - 1) * 5` %);
///   algunos firmwares mandan el % directo (> 21). `0` = mouse apagado o dormido.
/// - Familia Rival 3 / Rival 650: comando `AA 01`; respuesta `<nivel> ? <cargando>`
///   (rivalcfg) o con eco `AA <nivel> ? <cargando>` (steel-mouse). Se aceptan ambas.
struct SteelSeriesDriver: BatteryDriver {
    let id = "steelseries"
    let displayName = "SteelSeries"
    let brand = "SteelSeries"
    let status = DriverStatus.experimental

    enum Family { case aerox(wireless: Bool), rival }

    static let models: [Int: (name: String, family: Family)] = [
        0x183A: ("SteelSeries Aerox 3 Wireless", .aerox(wireless: false)),
        0x1838: ("SteelSeries Aerox 3 Wireless", .aerox(wireless: true)),
        0x187A: ("SteelSeries Aerox 3 Wireless CS2", .aerox(wireless: false)),
        0x1878: ("SteelSeries Aerox 3 Wireless CS2", .aerox(wireless: true)),
        0x1854: ("SteelSeries Aerox 5 Wireless", .aerox(wireless: false)),
        0x1852: ("SteelSeries Aerox 5 Wireless", .aerox(wireless: true)),
        0x185E: ("SteelSeries Aerox 5 Wireless Destiny 2", .aerox(wireless: false)),
        0x185C: ("SteelSeries Aerox 5 Wireless Destiny 2", .aerox(wireless: true)),
        0x1862: ("SteelSeries Aerox 5 Wireless Diablo IV", .aerox(wireless: false)),
        0x1860: ("SteelSeries Aerox 5 Wireless Diablo IV", .aerox(wireless: true)),
        0x185A: ("SteelSeries Aerox 9 Wireless", .aerox(wireless: false)),
        0x1858: ("SteelSeries Aerox 9 Wireless", .aerox(wireless: true)),
        0x1876: ("SteelSeries Aerox 9 Wireless WOW", .aerox(wireless: false)),
        0x1874: ("SteelSeries Aerox 9 Wireless WOW", .aerox(wireless: true)),
        0x1842: ("SteelSeries Prime Wireless", .aerox(wireless: false)),
        0x1840: ("SteelSeries Prime Wireless", .aerox(wireless: true)),
        0x184A: ("SteelSeries Prime Mini Wireless", .aerox(wireless: false)),
        0x1848: ("SteelSeries Prime Mini Wireless", .aerox(wireless: true)),
        0x1830: ("SteelSeries Rival 3 Wireless", .rival),
        0x1872: ("SteelSeries Rival 3 Wireless Gen 2", .rival),
        0x1726: ("SteelSeries Rival 650 Wireless", .rival),
        0x172B: ("SteelSeries Rival 650 Wireless", .rival),
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x1038 && Self.models[info.productID] != nil
            && info.usagePage == 0xFFC0 && info.maxOutputReportSize > 0
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        let command: [UInt8]
        switch model.family {
        case .aerox(let wireless): command = [wireless ? 0xD2 : 0x92]
        case .rival: command = [0xAA, 0x01]
        }
        var request = [UInt8](repeating: 0, count: max(info.maxOutputReportSize, command.count))
        request.replaceSubrange(0..<command.count, with: command)
        for _ in 0..<2 {
            let reading: BatteryReading? = channel.listen(timeout: 0.6, send: {
                channel.setOutput(reportID: 0, request)
            }) { raw in
                switch model.family {
                case .aerox: return Self.parseAerox(raw, command: command[0])
                case .rival: return Self.parseRival(raw)
                }
            }
            if let reading { return reading }
        }
        return nil
    }

    /// Respuesta `<eco> <nivel>` (con o sin un `00` de report ID delante).
    static func parseAerox(_ raw: [UInt8], command: UInt8) -> BatteryReading? {
        let r = raw.first == 0 && raw.count > 2 && raw[1] == command ? Array(raw.dropFirst()) : raw
        guard r.count >= 2, r[0] == command else { return nil }
        let value = Int(r[1] & 0x7F)
        guard value > 0 else { return nil }  // apagado o dormido, no 0 %
        let percent = value <= 21 ? (value - 1) * 5 : value
        guard (0...100).contains(percent) else { return nil }
        return BatteryReading(percent: percent, charging: r[1] & 0x80 != 0)
    }

    /// Respuesta con eco `AA <nivel> ? <carga>` o de 3 bytes `<nivel> ? <carga>`.
    static func parseRival(_ raw: [UInt8]) -> BatteryReading? {
        let r = raw.first == 0 && raw.count > 3 && raw[1] == 0xAA ? Array(raw.dropFirst()) : raw
        if r.count >= 4, r[0] == 0xAA {
            guard (1...100).contains(r[1]) else { return nil }
            return BatteryReading(percent: Int(r[1]), charging: r[3] != 0)
        }
        guard r.count >= 3, (1...100).contains(r[0]), r[2] <= 1 else { return nil }
        return BatteryReading(percent: Int(r[0]), charging: r[2] == 1)
    }
}
