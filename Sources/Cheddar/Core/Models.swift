import Foundation
import IOKit.hid

/// Nivel de confianza de un driver.
enum DriverStatus: String {
    /// Probado en hardware real.
    case verified
    /// Implementado a partir de documentación de terceros, sin probar en hardware por este proyecto.
    case experimental

    var title: String { self == .verified ? L("Verified") : L("Experimental") }
    /// Fixed English label for the CLI and issue reports.
    var cliTitle: String { self == .verified ? "Verified" : "Experimental" }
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

/// Un par usage page / usage de una top-level collection.
struct HIDUsagePair: Hashable {
    let page: Int
    let usage: Int
}

/// Una colección HID enumerada por IOKit, con las propiedades que usan los drivers para decidir.
struct HIDDeviceInfo {
    /// `nil` solo en dispositivos simulados (tests).
    let device: IOHIDDevice?
    let vendorID: Int
    let productID: Int
    let usagePage: Int
    let usage: Int
    /// Todas las top-level collections de la interfaz a la que pertenece esta colección
    /// (la primaria primero), para diagnóstico y `has(page:usage:)`.
    let usagePairs: [HIDUsagePair]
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
        usagePairs = Self.interfacePairs(device)
    }

    /// Dispositivo simulado (tests): sin servicio IOKit, no se puede abrir.
    init(vendorID: Int, productID: Int, usagePage: Int, usage: Int, usagePairs: [HIDUsagePair] = [],
         product: String = "", transport: String = "USB", locationID: Int = 0,
         maxInputReportSize: Int = 0, maxOutputReportSize: Int = 0, maxFeatureReportSize: Int = 0) {
        device = nil
        self.vendorID = vendorID
        self.productID = productID
        self.usagePage = usagePage
        self.usage = usage
        self.usagePairs = usagePairs.isEmpty ? [HIDUsagePair(page: usagePage, usage: usage)] : usagePairs
        self.product = product
        manufacturer = ""
        self.transport = transport
        self.locationID = locationID
        self.maxInputReportSize = maxInputReportSize
        self.maxOutputReportSize = maxOutputReportSize
        self.maxFeatureReportSize = maxFeatureReportSize
    }

    /// Las colecciones de una interfaz simulada, como `collections(of:)` para una real (tests).
    var simulatedCollections: [HIDDeviceInfo] {
        usagePairs.map {
            HIDDeviceInfo(vendorID: vendorID, productID: productID, usagePage: $0.page, usage: $0.usage,
                          usagePairs: usagePairs, product: product, transport: transport, locationID: locationID,
                          maxInputReportSize: maxInputReportSize, maxOutputReportSize: maxOutputReportSize,
                          maxFeatureReportSize: maxFeatureReportSize)
        }
    }

    /// Primaria + `DeviceUsagePairs`, sin duplicados.
    static func interfacePairs(_ device: IOHIDDevice) -> [HIDUsagePair] {
        func int(_ key: String) -> Int { (IOHIDDeviceGetProperty(device, key as CFString) as? Int) ?? 0 }
        let raw = (IOHIDDeviceGetProperty(device, kIOHIDDeviceUsagePairsKey as CFString) as? [[String: Any]]) ?? []
        var seen = Set<HIDUsagePair>()
        let primary = HIDUsagePair(page: int(kIOHIDPrimaryUsagePageKey), usage: int(kIOHIDPrimaryUsageKey))
        let pairs = raw.compactMap { dict -> HIDUsagePair? in
            guard let page = dict[kIOHIDDeviceUsagePageKey] as? Int, let usage = dict[kIOHIDDeviceUsageKey] as? Int else { return nil }
            return HIDUsagePair(page: page, usage: usage)
        }
        return ([primary] + pairs).filter { seen.insert($0).inserted }
    }

    /// ¿Alguna top-level collection de la interfaz tiene esta página (y usage, si se indica)?
    func has(page: Int, usage: Int? = nil) -> Bool {
        usagePairs.contains { $0.page == page && (usage == nil || $0.usage == usage) }
    }
    func hasPage(_ page: Int) -> Bool { has(page: page) }

    /// ¿Es esta entrada la colección primaria de su interfaz? (`--list --verbose` imprime el
    /// descriptor una sola vez por interfaz).
    var isPrimaryCollection: Bool { usagePairs.first == HIDUsagePair(page: usagePage, usage: usage) }

    /// Report descriptor en crudo de la interfaz (diagnóstico de `--list --verbose`).
    var reportDescriptor: [UInt8]? {
        guard let device, let data = IOHIDDeviceGetProperty(device, kIOHIDReportDescriptorKey as CFString) as? Data
        else { return nil }
        return [UInt8](data)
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

    var service: io_service_t { device.map(IOHIDDeviceGetService) ?? IO_OBJECT_NULL }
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
