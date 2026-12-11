import Foundation

/// AJAZZ AJ159P / AJ159 Pro y AJ179 V2 MAX con chip XCTECH: receptor `249A:5C2F` y cables
/// `248A:5C2E` (AJ159P) / `248A:5D2E` (AJ179 V2 MAX).
///
/// Protocolo documentado por Ajazz-AJ159P-Linux (MIT): en la interfaz vendor se envía el output
/// report de 32 bytes `10 00 …` (query "device info"); la respuesta es un input report
/// `10 <estado> 01 <len> <modelo ×4> … <carga>@12 <nivel>@13 <enlace>@14 … <checksum>@31`.
/// Semántica de `estado`, `carga` (1 cargando, 2 llena), `enlace` y checksum (suma de los bytes
/// 4…30) según ferloom/Wireless-Device-Battery-Monitor (GPL-3.0, solo hechos, `ajazz_aj179.rs`)
/// y HaloBattery (MIT). Por el receptor, `enlace = 0` o `estado ≠ 0` = mouse dormido/ausente.
/// El receptor además empuja frames `C0 <link> <pct>` (solo cuentan si `link != 0`).
struct AjazzXctechDriver: BatteryDriver {
    let id = "ajazz-xctech"
    let displayName = "AJAZZ AJ159P / AJ179 V2 MAX (XCTECH)"
    let brand = "AJAZZ"
    let status = DriverStatus.experimental

    static let queryDeviceInfo: UInt8 = 0x10
    static let receiver = (vid: 0x249A, pid: 0x5C2F)
    static let cables: [Int: String] = [0x5C2E: "AJAZZ AJ159P", 0x5D2E: "AJAZZ AJ179 V2 MAX"]

    static func isReceiver(_ vid: Int, _ pid: Int) -> Bool { vid == receiver.vid && pid == receiver.pid }
    static func isCable(_ vid: Int, _ pid: Int) -> Bool { vid == 0x248A && cables[pid] != nil }

    func matches(_ info: HIDDeviceInfo) -> Bool {
        (Self.isReceiver(info.vendorID, info.productID) || Self.isCable(info.vendorID, info.productID))
            && info.isVendorDefined && info.maxOutputReportSize >= 32
    }

    func modelName(for info: HIDDeviceInfo) -> String? {
        Self.isCable(info.vendorID, info.productID) ? Self.cables[info.productID] : nil
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let wired = Self.isCable(info.vendorID, info.productID)
        return channel.listen(timeout: 1.5, send: {
            var query = [UInt8](repeating: 0, count: 32)
            query[0] = Self.queryDeviceInfo
            channel.setOutput(reportID: 0, query)
        }, accept: { Self.parse($0, wired: wired) })
    }

    static func checksum(_ frame: [UInt8]) -> UInt8 {
        UInt8(truncatingIfNeeded: frame[4...30].reduce(0) { $0 + Int($1) })
    }

    static func parse(_ raw: [UInt8], wired: Bool = false) -> BatteryReading? {
        // macOS puede anteponer el report-id 0; se normaliza a "sin report-id".
        let frame = (raw.count == 33 && raw.first == 0) ? Array(raw.dropFirst()) : raw
        if frame.count >= 32, frame[0] == queryDeviceInfo, frame[2] == 0x01 {
            guard frame[31] == checksum(frame), frame[1] == 0, wired || frame[14] != 0,
                  (1...100).contains(frame[13]) else { return nil }
            let model = String(bytes: frame[4..<8], encoding: .ascii)?
                .trimmingCharacters(in: .controlCharacters.union(.whitespaces))
            let charging: Bool? = frame[12] <= 2 ? frame[12] != 0 : nil
            return BatteryReading(percent: Int(frame[13]), charging: charging,
                                  deviceName: model.flatMap { $0.isEmpty ? nil : "AJAZZ \($0)" })
        }
        if !wired, frame.count >= 3, frame[0] == 0xC0, frame[1] != 0, (1...100).contains(frame[2]) {
            return BatteryReading(percent: Int(frame[2]), charging: nil)
        }
        return nil
    }
}
