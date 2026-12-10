import Foundation
import IOKit

/// Mouses que macOS ya conoce (Bluetooth, Magic Mouse…): el sistema publica la propiedad
/// `BatteryPercent` en el IORegistry. No se envía nada al dispositivo.
struct GenericHIDBatteryDriver: BatteryDriver {
    let id = "generic-hid-battery"
    let displayName = "Batería nativa de macOS"
    let brand = "Bluetooth"
    let status = DriverStatus.verified

    func matches(_ info: HIDDeviceInfo) -> Bool {
        // Excluye el trackpad/teclado internos (transporte FIFO/SPI/SPU).
        let external = !["FIFO", "SPI", "SPU", "SPMI"].contains(info.transport)
        return external && info.usagePage == 0x01 && (info.usage == 0x02 || info.usage == 0x01)
            && Self.batteryPercent(info) != nil
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let percent = Self.batteryPercent(info), (0...100).contains(percent) else { return nil }
        return BatteryReading(percent: percent, charging: nil)
    }

    static func batteryPercent(_ info: HIDDeviceInfo) -> Int? {
        let service = info.service
        guard service != IO_OBJECT_NULL else { return nil }
        let options = IOOptionBits(kIORegistryIterateRecursively)
        let value = IORegistryEntrySearchCFProperty(service, kIOServicePlane, "BatteryPercent" as CFString,
                                                    kCFAllocatorDefault, options)
        return value as? Int
    }
}
