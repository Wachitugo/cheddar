import Foundation

/// AJAZZ AJ139 V2 MC (receptor `A8A5:2255`, cable `A8A4:2255`) y el receptor del VGN Dragonfly 3
/// Pro (`391D:1A03`), que responde la misma lectura.
///
/// Protocolo de werquess/ajazz-aj139-macos (MIT, `PROTOCOL.md`, "checked against a real
/// device"); el receptor VGN y la consulta de presencia, de ferloom/Wireless-Device-Battery-Monitor
/// (GPL-3.0, solo hechos, `ajazz_aj139.rs`). Colección `0xFF01` / `0x0010`, reports de 64 bytes
/// sin report ID:
/// - Batería: `55 30 A5 <chk> 2E 00…` (`chk` = byte bajo de la suma de los bytes 4…63 = `2E`);
///   respuesta `AA 30 …` con el nivel en el byte 8 y "con alimentación USB" en el byte 9.
/// - Presencia (solo receptor): `F0 ED 01` → `F0 ED 01 <estado>`; estado 1 = dormido/apagado.
/// El mouse también manda `AA FA …` espontáneos, que se ignoran. Nunca se envía `HEAD = AE`
/// (escritura de configuración).
struct AjazzAJ139Driver: BatteryDriver {
    let id = "ajazz-aj139"
    let displayName = "AJAZZ AJ139 V2 MC"
    let brand = "AJAZZ"
    let status = DriverStatus.experimental

    static func key(_ vid: Int, _ pid: Int) -> Int { vid << 16 | pid }
    static let models: [Int: (name: String, cable: Bool)] = [
        key(0xA8A5, 0x2255): ("AJAZZ AJ139 V2 MC", false),
        key(0xA8A4, 0x2255): ("AJAZZ AJ139 V2 MC", true),
        key(0x391D, 0x1A03): ("VGN Dragonfly 3 Pro", false),
    ]
    static let length = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        Self.models[Self.key(info.vendorID, info.productID)] != nil
            && info.usagePage == 0xFF01 && info.usage == 0x0010 && info.maxOutputReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[Self.key(info.vendorID, info.productID)]?.name }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[Self.key(info.vendorID, info.productID)],
              let channel = HIDChannel(info) else { return nil }
        if !model.cable {
            var online = [UInt8](repeating: 0, count: Self.length)
            online[0...2] = [0xF0, 0xED, 0x01]
            let state: UInt8? = channel.listen(timeout: 0.3, send: { channel.setOutput(reportID: 0, online) },
                                               accept: Self.parseOnline)
            if state == 1 { return nil }  // dormido o apagado
        }
        let request = Self.makeRequest()
        return channel.listen(timeout: 1.0, send: { channel.setOutput(reportID: 0, request) }, accept: { raw in
            guard let reading = Self.parse(raw), model.cable || reading.percent > 0 else { return nil }
            return reading
        })
    }

    static func makeRequest() -> [UInt8] {
        var r = [UInt8](repeating: 0, count: length)
        r[0...2] = [0x55, 0x30, 0xA5]
        r[4] = 0x2E
        r[3] = UInt8(truncatingIfNeeded: r[4...].reduce(0) { $0 + Int($1) })
        return r
    }

    static func parse(_ raw: [UInt8]) -> BatteryReading? {
        let r = raw.count == length + 1 && raw[0] == 0 ? Array(raw.dropFirst()) : raw
        guard r.count >= 10, r[0] == 0xAA, r[1] == 0x30, r[8] <= 100 else { return nil }
        return BatteryReading(percent: Int(r[8]), charging: r[9] != 0)
    }

    static func parseOnline(_ raw: [UInt8]) -> UInt8? {
        let r = raw.count == length + 1 && raw[0] == 0 ? Array(raw.dropFirst()) : raw
        guard r.count >= 4, Array(r[0...2]) == [0xF0, 0xED, 0x01] else { return nil }
        return r[3]
    }
}
