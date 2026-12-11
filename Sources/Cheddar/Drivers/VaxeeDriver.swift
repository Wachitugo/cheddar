import Foundation

/// VAXEE inalámbricos (VID `0x3057`, colección vendor `FF05`), sin VAXEE Control Center.
///
/// Protocolo del web driver de VAXEE (vcc.vaxee.co), portado por ryanlewis/mousebatt y
/// stuffz/mouse-battery-monitor; descrito y confirmado en un E1 Wireless por HaloBattery
/// `providers/vaxee.py` (MIT). Reimplementado desde la descripción:
/// - SET_FEATURE report `0x0E` (64 bytes): `0e a5 <cmd> 01 01 00…` (`01` = leer, 1 byte).
/// - ~100 ms después, GET_FEATURE `0x0E`: `0e a5 <cmd> <rw> <len> <dato>`; válido solo si repite `cmd`.
/// - `0x0B` = batería en pasos de 5 % (`dato × 5`, se rechaza > 20); `0x10` = cargando (≠ 0).
struct VaxeeDriver: BatteryDriver {
    let id = "vaxee"
    let displayName = "VAXEE"
    let brand = "VAXEE"
    let status = DriverStatus.experimental

    static let vendorID = 0x3057
    static let usagePage = 0xFF05
    static let reportID: UInt8 = 0x0E
    static let reportLength = 64
    static let batteryCommand: UInt8 = 0x0B
    static let chargingCommand: UInt8 = 0x10
    /// Receptores (tabla DefWireless del web driver); cualquier otro PID es el mouse por cable.
    static let dongles: Set<Int> = [0x1001, 0x1002, 0x2001, 0x2002]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == Self.vendorID && info.usagePage == Self.usagePage
            && info.maxFeatureReportSize >= Self.reportLength
    }

    func modelName(for info: HIDDeviceInfo) -> String? {
        let product = info.product.trimmingCharacters(in: .whitespaces)
        if Self.dongles.contains(info.productID) || product.isEmpty { return "Mouse VAXEE" }
        return product.uppercased().contains("VAXEE") ? product : "VAXEE \(product)"
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for attempt in 0..<2 {
            if attempt > 0 { usleep(300_000) }
            guard let raw = query(channel, Self.batteryCommand), let percent = Self.percent(fromSteps: raw) else { continue }
            let charging = query(channel, Self.chargingCommand).map { $0 != 0 }
            return BatteryReading(percent: percent, charging: charging)
        }
        return nil
    }

    private func query(_ channel: HIDChannel, _ command: UInt8) -> UInt8? {
        guard channel.setFeature(reportID: Self.reportID, Self.request(command)) else { return nil }
        usleep(100_000)
        guard let reply = channel.getFeature(reportID: Self.reportID, length: Self.reportLength) else { return nil }
        return Self.parse(reply, command: command)
    }

    static func request(_ command: UInt8) -> [UInt8] {
        var frame = [UInt8](repeating: 0, count: reportLength)
        frame.replaceSubrange(0..<5, with: [reportID, 0xA5, command, 0x01, 0x01])
        return frame
    }

    static func parse(_ r: [UInt8], command: UInt8) -> UInt8? {
        guard r.count >= 6, r[0] == reportID, r[1] == 0xA5, r[2] == command else { return nil }
        return r[5]
    }

    static func percent(fromSteps steps: UInt8) -> Int? {
        steps <= 20 ? Int(steps) * 5 : nil
    }
}
