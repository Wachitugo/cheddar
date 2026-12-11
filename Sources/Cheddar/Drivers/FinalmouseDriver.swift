import Foundation

/// Finalmouse UltralightX en su dongle 2.4G (`361D:0100`), colección vendor `FF00`.
///
/// Protocolo del configurador web oficial XPanel (xpanel.finalmouse.com, WebHID), descrito en
/// HaloBattery `providers/finalmouse.py` (MIT). Reimplementado desde la descripción:
/// - Output report `04` (63 bytes): `<largo> <0x80|cmd> <largo payload> <payload>`.
/// - Input report `05`: `<largo> <cmd> <largo payload> <payload>` (bit alto de `cmd` enmascarado).
/// - `36` estado del enlace (0 = sin mouse), `38` batería `<soc 0-100> <mV LE>`,
///   `5` voltaje `<mV LE>` (respaldo: el dongle probado nunca respondió `38`), `37` cargando.
/// Solo se envían esas cuatro consultas.
struct FinalmouseDriver: BatteryDriver {
    let id = "finalmouse"
    let displayName = "Finalmouse (XPanel)"
    let brand = "Finalmouse"
    let status = DriverStatus.experimental

    static let vendorID = 0x361D
    static let dongles: [Int: String] = [0x0100: "Finalmouse UltralightX"]
    static let reportSize = 63

    enum Command: UInt8 { case voltage = 5, link = 36, charging = 37, battery = 38 }

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && Self.dongles[info.productID] != nil && info.usagePage == 0xFF00
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.dongles[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        if let link = ask(channel, .link), link.first == 0 { return nil }
        var percent = ask(channel, .battery).flatMap(Self.parseBatteryStatus)
        if percent == nil { percent = ask(channel, .voltage).flatMap(Self.parseVoltage) }
        guard let percent else { return nil }
        let charging = ask(channel, .charging).map { $0.first == 1 }
        return BatteryReading(percent: percent, charging: charging)
    }

    private func ask(_ channel: HIDChannel, _ command: Command) -> [UInt8]? {
        let request = Self.request(command)
        return channel.listen(timeout: 0.5, send: {
            channel.setOutput(reportID: 0x04, request)
        }, accept: { frame in
            guard let (cmd, payload) = Self.parseFrame(frame), cmd == command.rawValue else { return nil }
            return payload
        })
    }

    static func request(_ command: Command) -> [UInt8] {
        var frame = [UInt8](repeating: 0, count: reportSize + 1)
        frame[0] = 0x04
        frame[1] = 2
        frame[2] = 0x80 | command.rawValue
        frame[3] = 0
        return frame
    }

    static func parseFrame(_ r: [UInt8]) -> (UInt8, [UInt8])? {
        guard r.count >= 4, r[0] == 0x05 else { return nil }
        let length = Int(r[3])
        guard r.count >= 4 + length else { return nil }
        return (r[2] & 0x7F, Array(r[4..<(4 + length)]))
    }

    static func parseBatteryStatus(_ payload: [UInt8]) -> Int? {
        guard payload.count >= 3, payload[0] <= 100 else { return nil }
        return Int(payload[0])
    }

    static func parseVoltage(_ payload: [UInt8]) -> Int? {
        guard payload.count >= 2 else { return nil }
        return percent(fromMillivolts: Int(payload[0]) | Int(payload[1]) << 8)
    }

    /// Curva de descarga de XPanel (V → %), lineal entre puntos.
    static func percent(fromMillivolts mv: Int) -> Int? {
        guard mv != 0, mv != 0xFFFF else { return nil }
        let volts = [3.0, 3.62, 3.66, 3.74, 3.88, 4.17, 4.38]
        let percents = [0.2, 5, 10, 25, 50, 75, 100]
        let v = Double(mv) / 1000
        if v >= volts.last! { return 100 }
        if v < volts[0] { return 0 }
        for i in 0..<(volts.count - 1) where v <= volts[i + 1] {
            let p = percents[i] + (percents[i + 1] - percents[i]) * (v - volts[i]) / (volts[i + 1] - volts[i])
            return Int((p + 0.5).rounded(.down))
        }
        return 100
    }
}
