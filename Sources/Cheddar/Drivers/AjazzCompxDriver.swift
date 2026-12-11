import Foundation

/// AJAZZ AJ159 con receptor Compx (`248A:5B2F`) o por cable (`248A:5B2E`).
///
/// Protocolo documentado por aj159-battery-plasmoid (MIT) y whiskerd (MIT):
/// feature report `0x0C` de 33 bytes. Petición `0C 01 20 00 <seq>`; el receptor ignora
/// una secuencia repetida, por eso se usa una aleatoria. Respuesta: `rx[2] == 0x20`,
/// `rx[6] != 0`, batería en `rx[0x12]`, estado en `rx[0x13]` (1 = cargando).
struct AjazzCompxDriver: BatteryDriver {
    let id = "ajazz-compx"
    let displayName = "AJAZZ AJ159 (Compx receiver)"
    let brand = "AJAZZ"
    let status = DriverStatus.experimental

    static let reportID: UInt8 = 0x0C
    static let reportLength = 33

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x248A && [0x5B2F, 0x5B2E].contains(info.productID)
            && info.maxFeatureReportSize >= Self.reportLength - 1
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for seq in [UInt8.random(in: 1...127), UInt8.random(in: 128...255)] {
            var request = [UInt8](repeating: 0, count: Self.reportLength)
            request[0] = Self.reportID
            request[1] = 0x01
            request[2] = 0x20
            request[4] = seq
            guard channel.setFeature(reportID: Self.reportID, request) else { return nil }
            for _ in 0..<5 {
                usleep(60_000)
                if let rx = channel.getFeature(reportID: Self.reportID, length: Self.reportLength),
                   let reading = Self.parse(rx) {
                    return reading
                }
            }
        }
        return nil
    }

    static func parse(_ rx: [UInt8]) -> BatteryReading? {
        guard rx.count > 0x13, rx[0] == reportID, rx[2] == 0x20, rx[6] != 0,
              (1...100).contains(rx[0x12]) else { return nil }
        return BatteryReading(percent: Int(rx[0x12]), charging: rx[0x13] == 1)
    }
}
