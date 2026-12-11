import Foundation
import IOKit.hid

/// Mouses y teclados que informan la batería con los usos **estándar** de HID (Battery Strength
/// `0x06:0x20` o Battery System `0x85`), p. ej. algunos receptores 2.4 GHz.
///
/// Solo lectura: pide el report con `GET_REPORT` (feature o input) o espera a que el dispositivo
/// lo envíe. Nunca envía `SET_REPORT`.
struct StandardHIDBatteryDriver: BatteryDriver {
    let id = "hid-standard-battery"
    let displayName = "Standard HID battery"
    let brand = "HID"
    let status = DriverStatus.experimental

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard !info.isInternal, info.isPrimaryCollection,
              info.has(page: 0x01, usage: 0x02) || info.has(page: 0x01, usage: 0x06),
              let descriptor = info.reportDescriptor else { return false }
        return HIDBatteryFields.find(in: descriptor) != nil
    }

    func brand(for info: HIDDeviceInfo) -> String { info.manufacturer.isEmpty ? brand : info.manufacturer }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let descriptor = info.reportDescriptor else { return nil }
        let parsed = HIDReportDescriptor.parse(descriptor)
        guard let fields = HIDBatteryFields.find(in: parsed), let channel = HIDChannel(info) else { return nil }
        let level = fields.level
        let length = max(parsed.reportLength(type: level.type, reportID: level.reportID), 2)
        let id = UInt8(truncatingIfNeeded: level.reportID)
        if level.type == .feature {
            return channel.getFeature(reportID: id, length: length).flatMap(fields.reading(from:))
        }
        if let report = channel.getInput(reportID: id, length: length), let reading = fields.reading(from: report) {
            return reading
        }
        // Algunos dispositivos solo envían la batería de vez en cuando: se escucha un momento.
        return channel.listen(timeout: 1.5, reportID: level.reportID != 0 ? id : nil, accept: fields.reading(from:))
    }
}

/// Dispositivos que Cheddar reconoce pero cuya batería todavía no sabe leer (falta una captura del
/// protocolo). Se muestran con un enlace al issue donde ayudar; no se les envía nada.
struct KnownUnsupportedDriver: BatteryDriver {
    let id: String
    let displayName: String
    let brand: String
    let status = DriverStatus.experimental
    let vendorID: Int
    let productIDs: Set<Int>
    let deviceKind: DeviceKind
    let helpURL: URL?

    static let keychronLink = KnownUnsupportedDriver(
        id: "keychron-link", displayName: "Keychron (Link receiver)", brand: "Keychron",
        vendorID: 0x3434, productIDs: [0xD031], deviceKind: .keyboard,
        helpURL: URL(string: "https://github.com/Wachitugo/cheddar/issues/2"))

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == vendorID && productIDs.contains(info.productID) && info.isPrimaryCollection
    }

    func modelName(for info: HIDDeviceInfo) -> String? { displayName }
    func kind(for info: HIDDeviceInfo) -> DeviceKind? { deviceKind }
    func read(_ info: HIDDeviceInfo) -> BatteryReading? { nil }
}
