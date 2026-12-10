import Foundation

/// Logitech HID++ 2.0: receptores Unifying / Bolt / Lightspeed y mouses por cable o Bluetooth.
///
/// Implementado desde la especificación pública de HID++ 2.0 (sin copiar código de Solaar):
/// - Long report `0x11` (20 bytes): `11 <devIdx> <featIdx> <func<<4 | swId> <params…>`.
/// - `IRoot` (índice 0x00), función 0 `getFeature(featureId)` → índice de la feature (0 = no existe).
/// - Batería, en orden de preferencia:
///   `0x1004` Unified Battery, función 1 `getStatus` → `[soc%, levels, chargingStatus, …]`;
///   `0x1000` Battery Level Status, función 0 → `[nivel%, siguiente, estado]`;
///   `0x1001` Battery Voltage, función 0 → `[mV hi, mV lo, flags]` (se convierte a %).
/// - Errores: featIdx `0x8F` (HID++ 1.0) o `0xFF` (HID++ 2.0).
/// - Device index `0xFF` para conexión directa; `1…6` para dispositivos tras un receptor.
struct LogitechHIDPPDriver: BatteryDriver {
    let id = "logitech-hidpp20"
    let displayName = "Logitech (HID++ 2.0)"
    let brand = "Logitech"
    let status = DriverStatus.experimental

    static let longReportID: UInt8 = 0x11
    static let softwareID: UInt8 = 0x0B
    static let timeout: TimeInterval = 0.3

    func matches(_ info: HIDDeviceInfo) -> Bool {
        // La colección "long" (usage 0x02) de la página vendor 0xFF00 acepta reports 0x11.
        info.vendorID == 0x046D && info.usagePage == 0xFF00 && info.usage == 0x02
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let isReceiver = info.product.lowercased().contains("receiver")
        let indices: [UInt8] = isReceiver ? [1, 2, 3, 4, 5, 6] : [0xFF, 1, 2, 3, 4, 5, 6]
        for index in indices {
            if let reading = readBattery(channel, deviceIndex: index) { return reading }
        }
        return nil
    }

    private func readBattery(_ channel: HIDChannel, deviceIndex: UInt8) -> BatteryReading? {
        // Si el primer getFeature no responde, no hay dispositivo en ese índice.
        guard let unified = featureIndex(channel, deviceIndex, feature: 0x1004) else { return nil }
        if unified != 0, let p = request(channel, deviceIndex, featureIndex: unified, function: 1),
           (0...100).contains(p[0]) {
            return BatteryReading(percent: Int(p[0]), charging: [1, 2].contains(p[2]))
        }
        if let level = featureIndex(channel, deviceIndex, feature: 0x1000), level != 0,
           let p = request(channel, deviceIndex, featureIndex: level, function: 0),
           (1...100).contains(p[0]) {
            return BatteryReading(percent: Int(p[0]), charging: [1, 2].contains(p[2]))
        }
        if let voltage = featureIndex(channel, deviceIndex, feature: 0x1001), voltage != 0,
           let p = request(channel, deviceIndex, featureIndex: voltage, function: 0) {
            let millivolts = Int(p[0]) << 8 | Int(p[1])
            guard millivolts > 0 else { return nil }
            return BatteryReading(percent: Self.percent(fromMillivolts: millivolts), charging: p[2] & 0x80 != 0)
        }
        return nil
    }

    /// Índice de una feature (0 = no soportada) o `nil` si el dispositivo no respondió.
    private func featureIndex(_ channel: HIDChannel, _ deviceIndex: UInt8, feature: UInt16) -> UInt8? {
        request(channel, deviceIndex, featureIndex: 0x00, function: 0,
                params: [UInt8(feature >> 8), UInt8(feature & 0xFF)])?[0]
    }

    /// Envía una petición y devuelve los 16 bytes de parámetros de la respuesta.
    private func request(_ channel: HIDChannel, _ deviceIndex: UInt8, featureIndex: UInt8,
                         function: UInt8, params: [UInt8] = []) -> [UInt8]? {
        var report = [UInt8](repeating: 0, count: 20)
        report[0] = Self.longReportID
        report[1] = deviceIndex
        report[2] = featureIndex
        report[3] = (function << 4) | Self.softwareID
        for (i, byte) in params.prefix(16).enumerated() { report[4 + i] = byte }

        return channel.listen(timeout: Self.timeout, send: {
            channel.setOutput(reportID: Self.longReportID, report)
        }, accept: { frame -> [UInt8]? in
            guard frame.count >= 7, frame[0] == 0x10 || frame[0] == 0x11, frame[1] == deviceIndex else { return nil }
            // Error HID++ 1.0 (8F) o 2.0 (FF) que corresponde a nuestra petición → abortar.
            if frame[2] == 0x8F || frame[2] == 0xFF {
                return frame[3] == featureIndex ? [] : nil
            }
            guard frame[0] == 0x11, frame.count >= 20, frame[2] == featureIndex,
                  frame[3] == report[3] else { return nil }
            return Array(frame[4..<20])
        }).flatMap { $0.isEmpty ? nil : $0 }
    }

    /// Curva aproximada de una celda LiPo de 1S (mV → %), interpolada linealmente.
    static func percent(fromMillivolts mv: Int) -> Int {
        let curve: [(mv: Int, pct: Int)] = [
            (4150, 100), (4050, 90), (3970, 80), (3900, 70), (3840, 60),
            (3800, 50), (3770, 40), (3740, 30), (3700, 20), (3650, 10), (3500, 0),
        ]
        if mv >= curve[0].mv { return 100 }
        for (high, low) in zip(curve, curve.dropFirst()) where mv >= low.mv {
            let t = Double(mv - low.mv) / Double(high.mv - low.mv)
            return low.pct + Int((Double(high.pct - low.pct) * t).rounded())
        }
        return 0
    }
}
