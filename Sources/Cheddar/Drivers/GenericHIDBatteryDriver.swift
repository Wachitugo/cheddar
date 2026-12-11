import Foundation
import IOKit

/// Mouses y teclados que macOS ya conoce (Bluetooth, Magic Mouse/Keyboard, Logitech/Keychron por
/// Bluetooth…): el sistema publica la propiedad `BatteryPercent` en el IORegistry, la misma que
/// muestra el menú de Bluetooth. No se envía nada al dispositivo.
struct GenericHIDBatteryDriver: BatteryDriver {
    let id = "generic-hid-battery"
    let displayName = "macOS battery (Bluetooth)"
    let brand = "Bluetooth"
    let status = DriverStatus.verified

    /// Colecciones que identifican un mouse, puntero o teclado.
    static let usages: Set<Int> = [0x01, 0x02, 0x06]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        // Excluye el trackpad/teclado internos (transporte FIFO/SPI/SPU).
        !info.isInternal && info.usagePage == 0x01 && Self.usages.contains(info.usage)
            && Self.batteryPercent(info) != nil
    }

    func brand(for info: HIDDeviceInfo) -> String { info.manufacturer.isEmpty ? brand : info.manufacturer }

    func kind(for info: HIDDeviceInfo) -> DeviceKind? {
        DeviceKind.infer(product: info.product, pairs: info.usagePairs) ?? (info.isKeyboard ? .keyboard : .mouse)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let percent = Self.batteryPercent(info), (0...100).contains(percent) else { return nil }
        return BatteryReading(percent: percent, charging: nil)
    }

    static func property(_ info: HIDDeviceInfo, _ key: String) -> Any? {
        let service = info.service
        guard service != IO_OBJECT_NULL else { return nil }
        let options = IOOptionBits(kIORegistryIterateRecursively)
        return IORegistryEntrySearchCFProperty(service, kIOServicePlane, key as CFString, kCFAllocatorDefault, options)
    }

    static func batteryPercent(_ info: HIDDeviceInfo) -> Int? { property(info, "BatteryPercent") as? Int }
}
