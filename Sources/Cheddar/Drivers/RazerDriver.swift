import Foundation

/// Razer (VID `0x1532`), protocolo de feature reports de 90 bytes documentado por el
/// proyecto openrazer (reimplementado desde la descripción del formato, sin copiar código):
///
/// `status, transactionID, remaining(2), protocolType, dataSize, class, command, args[80], crc, 0`
/// - Batería: clase `0x07`, comando `0x80` → `args[1]` (0…255) escalado a %.
/// - Carga: clase `0x07`, comando `0x84` → `args[1] == 1`.
/// - `crc` = XOR de los bytes 2…87. Respuesta correcta: `status == 0x02`.
/// - Transaction ID: `0x1F` en inalámbricos recientes (Viper V2/V3 Pro, DeathAdder V3 Pro, Basilisk V3 Pro,
///   Naga V2 Pro, Cobra Pro…), `0x3F` (Viper Ultimate, DeathAdder V2 Pro…), `0xFF` en los antiguos y
///   `0x80` en el Mamba Wireless (openrazer `razermouse_driver.c`, solo los datos); se prueban todos.
/// - Cubre cualquier PID `1532:*` con un feature report de 90 bytes, incluidos los dongles HyperSpeed.
struct RazerDriver: BatteryDriver {
    let id = "razer"
    let displayName = "Razer"
    let brand = "Razer"
    let status = DriverStatus.experimental

    static let reportLength = 90
    static let transactionIDs: [UInt8] = [0x1F, 0x3F, 0xFF, 0x80]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x1532 && info.isMouse && info.maxFeatureReportSize >= Self.reportLength
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for transaction in Self.transactionIDs {
            guard let level = query(channel, transaction: transaction, command: 0x80) else { continue }
            let charging = query(channel, transaction: transaction, command: 0x84).map { $0 == 1 }
            let percent = Int((Double(level) / 255 * 100).rounded())
            return BatteryReading(percent: percent, charging: charging)
        }
        return nil
    }

    /// Devuelve `args[1]` de la respuesta, o `nil` si el dispositivo no lo soporta.
    private func query(_ channel: HIDChannel, transaction: UInt8, command: UInt8) -> UInt8? {
        let request = Self.makeReport(transaction: transaction, commandClass: 0x07, command: command, dataSize: 0x02)
        guard channel.setFeature(reportID: 0, request) else { return nil }
        for _ in 0..<3 {
            usleep(50_000)
            guard var r = channel.getFeature(reportID: 0, length: Self.reportLength + 1) else { continue }
            if r.count == Self.reportLength + 1 && r[0] == 0 && r[1] != 0 { r.removeFirst() } // report-id 0 prefijado
            guard r.count >= 10, r[1] == transaction, r[6] == 0x07, r[7] == command else { continue }
            switch r[0] {
            case 0x02: return r[9]              // éxito
            case 0x01: continue                 // ocupado, reintentar
            default: return nil                 // fallo / no soportado / timeout
            }
        }
        return nil
    }

    static func makeReport(transaction: UInt8, commandClass: UInt8, command: UInt8, dataSize: UInt8) -> [UInt8] {
        var r = [UInt8](repeating: 0, count: reportLength)
        r[1] = transaction
        r[5] = dataSize
        r[6] = commandClass
        r[7] = command
        r[88] = r[2..<88].reduce(0, ^)
        return r
    }
}
