import Foundation

/// Receptores con la trama de 17 bytes "report 0x08 → respuesta 0x09" (familia Compx), pero
/// con la petición como **feature report** y la respuesta como **input report**:
///
/// - Endgame Gear XM2we (`3367:1961`): okms/xm2we-linux, PROTOCOL.md (Framing / Battery),
///   descrito en HaloBattery `providers/endgame_we.py` (MIT).
/// - DAREU A950 (`260D:1074`, `260D:1084`): vamyane/MousePower (MIT) vía HaloBattery
///   `providers/dareu.py`; trama real `09 04 00 00 00 02 5a 00 … ec` = 90 %.
/// - Fantech Helios Go XD5 (`25A7:FA7B` cable, `FA7C` receptor) y Redragon Invader Pro
///   (`25A7:FA7E`, nivel en décimas): OemDrv de Fantech / jarjut/xd5-go-web vía HaloBattery
///   `providers/fantech.py` (MIT).
///
/// Petición: `08 04 00…00 <chk>` (17 bytes, `chk = 0x55 − suma`), comando `0x04` = batería.
/// Respuesta: `09 04 <estado> 00 00 <len> <nivel> <carga> … <chk>`.
/// Solo lectura: únicamente se construye el comando `0x04`.
struct Report08Driver: BatteryDriver {
    let id: String
    let displayName: String
    let brand: String
    let status = DriverStatus.experimental

    let vendorID: Int
    let models: [Int: String]
    /// El nivel viene en décimas (Redragon Invader Pro).
    let tenthsPIDs: Set<Int>

    static let endgameGear = Report08Driver(
        id: "endgame-xm2we", displayName: "Endgame Gear XM2we", brand: "Endgame Gear",
        vendorID: 0x3367, models: [0x1961: "Endgame Gear XM2we"], tenthsPIDs: [])
    static let dareu = Report08Driver(
        id: "dareu", displayName: "DAREU (Compx receiver)", brand: "DAREU",
        vendorID: 0x260D, models: [0x1074: "DAREU A950", 0x1084: "Mouse DAREU (2.4G)"], tenthsPIDs: [])
    static let fantech = Report08Driver(
        id: "fantech", displayName: "Fantech / Redragon (report 0x08)", brand: "Fantech",
        vendorID: 0x25A7, models: [
            0xFA7B: "Fantech Helios Go XD5", 0xFA7C: "Fantech Helios Go XD5",
            0xFA7E: "Redragon Invader Pro",
        ], tenthsPIDs: [0xFA7E])

    static let all = [endgameGear, dareu, fantech]

    static let frameLength = 17
    static let batteryCommand: UInt8 = 0x04

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == vendorID && models[info.productID] != nil
            && info.usagePage == 0xFF02 && info.usage == 0x0002
            && info.maxFeatureReportSize >= Self.frameLength
    }

    func modelName(for info: HIDDeviceInfo) -> String? { models[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let tenths = tenthsPIDs.contains(info.productID)
        let request = Self.request()
        for _ in 0..<2 {
            let reading = channel.listen(timeout: 0.5, send: {
                channel.setFeature(reportID: request[0], request)
            }, accept: { Self.parse($0, tenths: tenths) })
            if let reading { return reading }
            // Algunos receptores dejan la respuesta en el propio feature report.
            if let r = channel.getFeature(reportID: 0x08, length: Self.frameLength),
               let reading = Self.parse(r, tenths: tenths) {
                return reading
            }
        }
        return nil
    }

    static func request() -> [UInt8] {
        var frame = [UInt8](repeating: 0, count: frameLength)
        frame[0] = 0x08
        frame[1] = batteryCommand
        frame[16] = checksum(frame[0..<16])
        return frame
    }

    static func checksum(_ bytes: ArraySlice<UInt8>) -> UInt8 {
        UInt8(truncatingIfNeeded: 0x55 &- bytes.reduce(0) { $0 &+ Int($1) })
    }

    /// Respuesta `09 04 <estado> 00 00 <len> <nivel> <carga>`; también acepta la variante
    /// `08 04 …` (respuesta en el feature report). Si la trama trae 17 bytes, valida el checksum.
    static func parse(_ r: [UInt8], tenths: Bool = false) -> BatteryReading? {
        guard r.count >= 8, r[0] == 0x09 || r[0] == 0x08, r[1] == batteryCommand else { return nil }
        if r.count >= frameLength, checksum(r[0..<16]) != r[16] { return nil }
        if r[0] == 0x09, r[2] != 0 { return nil }          // estado 1 = ack vacío
        let raw = Int(r[6])
        let level = tenths ? raw * 10 : raw
        guard raw >= 1, level <= 100, r[7] <= 1 else { return nil }
        return BatteryReading(percent: level, charging: r[7] == 1)
    }
}
