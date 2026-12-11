import Foundation
import IOKit.hid

/// Nivel de confianza de un driver.
enum DriverStatus: String {
    /// Probado en hardware real.
    case verified
    /// Implementado a partir de documentación de terceros, sin probar en hardware por este proyecto.
    case experimental

    var title: String { self == .verified ? "Verificado" : "Experimental" }
}

/// Resultado de una consulta de batería.
struct BatteryReading: Equatable {
    /// Porcentaje de carga (0…100).
    var percent: Int
    /// `true` cargando, `false` descargando, `nil` si el protocolo no lo informa.
    var charging: Bool?
    /// Nombre del mouse si el protocolo lo informa (p. ej. modelo detrás de un receptor).
    var deviceName: String?
}

/// Una colección HID enumerada por IOKit, con las propiedades que usan los drivers para decidir.
struct HIDDeviceInfo {
    let device: IOHIDDevice
    let vendorID: Int
    let productID: Int
    let usagePage: Int
    let usage: Int
    let product: String
    let manufacturer: String
    let transport: String
    let locationID: Int
    let maxInputReportSize: Int
    let maxOutputReportSize: Int
    let maxFeatureReportSize: Int

    /// Colección principal del dispositivo, o la colección `(usagePage, usage)` indicada.
    init(_ device: IOHIDDevice, collection: (usagePage: Int, usage: Int)? = nil) {
        func int(_ key: String) -> Int { (IOHIDDeviceGetProperty(device, key as CFString) as? Int) ?? 0 }
        func str(_ key: String) -> String {
            ((IOHIDDeviceGetProperty(device, key as CFString) as? String) ?? "")
                .trimmingCharacters(in: .whitespacesAndNewlines)
        }
        self.device = device
        vendorID = int(kIOHIDVendorIDKey)
        productID = int(kIOHIDProductIDKey)
        usagePage = collection?.usagePage ?? int(kIOHIDPrimaryUsagePageKey)
        usage = collection?.usage ?? int(kIOHIDPrimaryUsageKey)
        product = str(kIOHIDProductKey)
        manufacturer = str(kIOHIDManufacturerKey)
        transport = str(kIOHIDTransportKey)
        locationID = int(kIOHIDLocationIDKey)
        maxInputReportSize = int(kIOHIDMaxInputReportSizeKey)
        maxOutputReportSize = int(kIOHIDMaxOutputReportSizeKey)
        maxFeatureReportSize = int(kIOHIDMaxFeatureReportSizeKey)
    }

    /// Una entrada por cada colección de nivel superior del dispositivo.
    ///
    /// macOS crea un `IOHIDDevice` por interfaz USB, no por colección: si una interfaz declara
    /// varias colecciones (p. ej. HID++ de Logitech, `FF00:0001` corta + `FF00:0002` larga),
    /// `PrimaryUsage` solo informa la primera. Los drivers comparan `usagePage`/`usage`, así que
    /// se expone cada par de `DeviceUsagePairs` como su propia entrada (mismo `IOHIDDevice`).
    static func collections(of device: IOHIDDevice) -> [HIDDeviceInfo] {
        let primary = HIDDeviceInfo(device)
        let pairs = (IOHIDDeviceGetProperty(device, kIOHIDDeviceUsagePairsKey as CFString) as? [[String: Any]]) ?? []
        var seen: Set<Int> = [primary.usagePage << 16 | primary.usage]
        var result = [primary]
        for pair in pairs {
            guard let page = pair[kIOHIDDeviceUsagePageKey] as? Int, let usage = pair[kIOHIDDeviceUsageKey] as? Int,
                  seen.insert(page << 16 | usage).inserted else { continue }
            result.append(HIDDeviceInfo(device, collection: (page, usage)))
        }
        return result
    }

    var service: io_service_t { IOHIDDeviceGetService(device) }
    var isVendorDefined: Bool { usagePage >= 0xFF00 }
    var isMouse: Bool { usagePage == 0x01 && usage == 0x02 }
    var vidPid: String { String(format: "%04X:%04X", vendorID, productID) }
}

/// Un mouse detectado: el dispositivo físico (agrupado) y el driver que sabe leerlo.
struct DetectedMouse: Identifiable {
    let id: String
    let info: HIDDeviceInfo
    let driver: any BatteryDriver

    var name: String {
        driver.modelName(for: info) ?? (info.product.isEmpty ? driver.displayName : info.product)
    }
    var brand: String { driver.brand }
}

/// Último estado conocido de un mouse.
struct MouseState: Equatable {
    var percent: Int?
    var charging: Bool?
    var modelName: String?
    var updated: Date?
    /// La última consulta falló y se muestra un valor guardado (mouse dormido o apagado).
    var stale = false
}
