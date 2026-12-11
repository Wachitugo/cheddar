import Foundation

/// BenQ ZOWIE inalámbricos (VID `0x04A5`). Dos protocolos de solo lectura, descritos en
/// HaloBattery `providers/zowie.py` (MIT), que sigue a zowie-battery-tray (MIT):
/// - EC-CW (receptor `8006`, cable `8005`): output de 64 bytes sin report ID `a5 03`;
///   la respuesta empieza con milivoltios (LE) y luego el porcentaje. 0 mV = mouse no enlazado.
/// - DW / U2 (receptores `800A` / `8008`): output report `08` `b4 15` en la página `FF03`,
///   respuesta input report `09` en `FF04`: mV/10 en bytes 1-2 (BE) y byte 4 == `C8`.
/// Solo se envían los comandos de batería: otros comandos del EC-CW reinician el receptor.
/// ZOWIE no expone estado de carga, así que `charging` queda desconocido.
struct ZowieDriver: BatteryDriver {
    let id = "zowie"
    let displayName = "BenQ ZOWIE"
    let brand = "ZOWIE"
    let status = DriverStatus.experimental

    static let vendorID = 0x04A5
    static let cwPIDs: Set<Int> = [0x8005, 0x8006]
    static let dwPIDs: Set<Int> = [0x8008, 0x800A]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard info.vendorID == Self.vendorID else { return false }
        if Self.cwPIDs.contains(info.productID) {
            return (info.usagePage == 0x00FF || info.usagePage >= 0xFF00) && info.maxOutputReportSize >= 64
        }
        return Self.dwPIDs.contains(info.productID) && info.usagePage == 0xFF03
    }

    func modelName(for info: HIDDeviceInfo) -> String? {
        switch info.productID {
        case 0x8005, 0x8006: return "ZOWIE EC-CW"
        case 0x8008: return "ZOWIE U2"
        default: return info.product.isEmpty ? "Mouse ZOWIE DW" : info.product
        }
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        if Self.cwPIDs.contains(info.productID) {
            var request = [UInt8](repeating: 0, count: 64)
            request[0] = 0xA5
            request[1] = 0x03
            return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0, request) }, accept: Self.parseCW)
        }
        var request = [UInt8](repeating: 0, count: 16)
        request[0] = 0x08
        request[1] = 0xB4
        request[2] = 0x15
        return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0x08, request) }, accept: Self.parseDW)
    }

    static func parseCW(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 3 else { return nil }
        let mv = Int(r[0]) | Int(r[1]) << 8
        guard (3000...4500).contains(mv) else { return nil }
        let percent = (1...100).contains(r[2]) ? Int(r[2]) : Self.percent(fromMillivolts: mv)
        return BatteryReading(percent: percent, charging: nil)
    }

    static func parseDW(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 5, r[0] == 0x09, r[1] != 0xE6, r[4] == 0xC8 else { return nil }
        let mv = (Int(r[1]) << 8 | Int(r[2])) * 10
        guard mv > 0 else { return nil }
        return BatteryReading(percent: percent(fromMillivolts: mv), charging: nil)
    }

    /// Umbrales de los LED del mouse (zowie-battery / zowie-battery-tray), lineal entre puntos.
    static func percent(fromMillivolts mv: Int) -> Int {
        let volts = [4200, 4000, 3890, 3760, 3680, 3500]
        let percents = [100, 75, 50, 25, 10, 0]
        if mv >= volts[0] { return 100 }
        if mv <= volts.last! { return 0 }
        for i in 0..<(volts.count - 1) where mv >= volts[i + 1] {
            let span = Double(mv - volts[i + 1]) / Double(volts[i] - volts[i + 1])
            return Int((Double(percents[i + 1]) + span * Double(percents[i] - percents[i + 1])).rounded())
        }
        return 0
    }
}
