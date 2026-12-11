import Foundation

/// Cooler Master MM712 / MM731 (VID `0x2516`): receptor compartido `01B7`, cables `0169` (MM712)
/// y `0167` (MM731).
///
/// Protocolo de syntactic-spice/coolermaster-usb-protocol y riVFerd/MM731-Controller, tal como
/// lo documenta HaloBattery (MIT, `providers/coolermaster.py`). Colección vendor `0xFF0A`
/// (interfaz 3):
/// - Petición: output sin report ID `46 81 00` + ceros.
/// - Respuesta `47 81 <modelo> …`: byte 10 nivel, byte 11 ≠ 0 cargando, byte 12 transporte;
///   modelo `0x50` = MM712, `0x70` = MM731.
struct CoolerMasterDriver: BatteryDriver {
    let id = "coolermaster"
    let displayName = "Cooler Master MM712 / MM731"
    let brand = "Cooler Master"
    let status = DriverStatus.experimental

    static let models: [Int: String] = [0x01B7: "Cooler Master MM712 / MM731", 0x0169: "Cooler Master MM712",
                                        0x0167: "Cooler Master MM731"]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x2516 && Self.models[info.productID] != nil && info.usagePage == 0xFF0A
            && info.maxOutputReportSize >= 3
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: max(info.maxOutputReportSize, 3))
        request[0] = 0x46
        request[1] = 0x81
        for _ in 0..<2 {
            if let reading: BatteryReading = channel.listen(timeout: 0.5, send: { channel.setOutput(reportID: 0, request) },
                                                            accept: Self.parse) {
                return reading
            }
        }
        return nil
    }

    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 13, r[0] == 0x47, r[1] == 0x81, (1...100).contains(r[10]) else { return nil }
        let name: String? = r[2] == 0x50 ? "Cooler Master MM712" : r[2] == 0x70 ? "Cooler Master MM731" : nil
        return BatteryReading(percent: Int(r[10]), charging: r[11] != 0, deviceName: name)
    }
}
