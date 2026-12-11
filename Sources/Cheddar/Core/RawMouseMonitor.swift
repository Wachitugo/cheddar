import Combine
import Foundation
import IOKit.hid

/// Un mouse HID (colección Generic Desktop / Mouse) que se puede medir.
struct MouseTarget: Identifiable, Hashable {
    let vendorID: Int
    let productID: Int
    let locationID: Int
    let name: String
    var id: String { String(format: "%04x:%04x:%08x", vendorID, productID, locationID) }
    var vidPid: String { String(format: "%04X:%04X", vendorID, productID) }

    var matching: [String: Any] {
        [kIOHIDVendorIDKey: vendorID, kIOHIDProductIDKey: productID, kIOHIDLocationIDKey: locationID,
         kIOHIDPrimaryUsagePageKey: kHIDPage_GenericDesktop, kIOHIDPrimaryUsageKey: kHIDUsage_GD_Mouse]
    }
}

/// Estado del permiso "Monitoreo de entrada", necesario para leer el movimiento crudo.
enum InputMonitoringAccess {
    case granted, denied, unknown

    static var current: InputMonitoringAccess {
        switch IOHIDCheckAccess(kIOHIDRequestTypeListenEvent) {
        case kIOHIDAccessTypeGranted: return .granted
        case kIOHIDAccessTypeDenied: return .denied
        default: return .unknown
        }
    }

    /// Muestra el aviso del sistema la primera vez. Devuelve `true` si ya está concedido.
    @discardableResult
    static func request() -> Bool { IOHIDRequestAccess(kIOHIDRequestTypeListenEvent) }

    static let settingsURL = URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent")!
}

/// Cuenta el movimiento crudo (cuentas del sensor, sin la aceleración de macOS) y los
/// reports por segundo de los mouses elegidos.
///
/// Solo abre los dispositivos mientras mide (`kIOHIDOptionsTypeNone`, sin "seize": el mouse
/// sigue moviendo el puntero con normalidad) y los cierra en `stop()`.
final class RawMouseMonitor: ObservableObject {
    @Published private(set) var sumX = 0
    @Published private(set) var sumY = 0
    @Published private(set) var isRunning = false

    private var rawX = 0
    private var rawY = 0
    /// Instantes (segundos, reloj monotónico) de cada report recibido, sin duplicados.
    private(set) var reportTimes: [TimeInterval] = []
    private var lastStamp: UInt64 = 0
    private var manager: IOHIDManager?
    private var publishTimer: Timer?
    private let timebase: mach_timebase_info_data_t = {
        var info = mach_timebase_info_data_t()
        mach_timebase_info(&info)
        return info
    }()

    /// Mouses externos conectados (se omite el trackpad / teclado internos).
    static func availableMice() -> [MouseTarget] {
        let manager = IOHIDManagerCreate(kCFAllocatorDefault, IOOptionBits(kIOHIDOptionsTypeNone))
        IOHIDManagerSetDeviceMatching(manager, [kIOHIDPrimaryUsagePageKey: kHIDPage_GenericDesktop,
                                                kIOHIDPrimaryUsageKey: kHIDUsage_GD_Mouse] as CFDictionary)
        let devices = (IOHIDManagerCopyDevices(manager) as? Set<IOHIDDevice>) ?? []
        var seen = Set<String>()
        return devices.compactMap { device -> MouseTarget? in
            let info = HIDDeviceInfo(device)
            guard !isBuiltIn(info) else { return nil }
            let name = info.product.isEmpty ? "Mouse \(info.vidPid)" : info.product
            let target = MouseTarget(vendorID: info.vendorID, productID: info.productID,
                                     locationID: info.locationID, name: name)
            return seen.insert(target.id).inserted ? target : nil
        }.sorted { $0.name < $1.name }
    }

    static func isBuiltIn(_ info: HIDDeviceInfo) -> Bool {
        ["FIFO", "SPI", "SPU"].contains(info.transport) || info.product.localizedCaseInsensitiveContains("Internal")
    }

    /// Empieza a contar. `targets` vacío = todos los mouses externos.
    /// Devuelve `false` si no se pudo abrir (normalmente por falta de permiso).
    @discardableResult
    func start(targets: [MouseTarget]) -> Bool {
        stop()
        reset()
        let chosen = targets.isEmpty ? Self.availableMice() : targets
        let manager = IOHIDManagerCreate(kCFAllocatorDefault, IOOptionBits(kIOHIDOptionsTypeNone))
        if chosen.isEmpty {
            IOHIDManagerSetDeviceMatching(manager, [kIOHIDPrimaryUsagePageKey: kHIDPage_GenericDesktop,
                                                    kIOHIDPrimaryUsageKey: kHIDUsage_GD_Mouse] as CFDictionary)
        } else {
            IOHIDManagerSetDeviceMatchingMultiple(manager, chosen.map(\.matching) as CFArray)
        }
        let context = Unmanaged.passUnretained(self).toOpaque()
        IOHIDManagerRegisterInputValueCallback(manager, { context, _, _, value in
            guard let context else { return }
            Unmanaged<RawMouseMonitor>.fromOpaque(context).takeUnretainedValue().handle(value)
        }, context)
        IOHIDManagerScheduleWithRunLoop(manager, CFRunLoopGetMain(), CFRunLoopMode.defaultMode.rawValue)
        guard IOHIDManagerOpen(manager, IOOptionBits(kIOHIDOptionsTypeNone)) == kIOReturnSuccess else {
            IOHIDManagerUnscheduleFromRunLoop(manager, CFRunLoopGetMain(), CFRunLoopMode.defaultMode.rawValue)
            return false
        }
        self.manager = manager
        isRunning = true
        publishTimer = Timer.scheduledTimer(withTimeInterval: 0.1, repeats: true) { [weak self] _ in self?.publish() }
        return true
    }

    func stop() {
        publishTimer?.invalidate()
        publishTimer = nil
        if let manager {
            IOHIDManagerRegisterInputValueCallback(manager, nil, nil)
            IOHIDManagerUnscheduleFromRunLoop(manager, CFRunLoopGetMain(), CFRunLoopMode.defaultMode.rawValue)
            IOHIDManagerClose(manager, IOOptionBits(kIOHIDOptionsTypeNone))
        }
        manager = nil
        publish()
        isRunning = false
    }

    func reset() {
        rawX = 0; rawY = 0; reportTimes.removeAll(); lastStamp = 0
        publish()
    }

    deinit { stop() }

    private func publish() {
        if sumX != rawX { sumX = rawX }
        if sumY != rawY { sumY = rawY }
    }

    private func handle(_ value: IOHIDValue) {
        let element = IOHIDValueGetElement(value)
        guard IOHIDElementGetUsagePage(element) == UInt32(kHIDPage_GenericDesktop),
              IOHIDElementIsRelative(element) else { return }
        let delta = IOHIDValueGetIntegerValue(value)
        switch IOHIDElementGetUsage(element) {
        case UInt32(kHIDUsage_GD_X): rawX += delta
        case UInt32(kHIDUsage_GD_Y): rawY += delta
        default: return
        }
        // X e Y del mismo report comparten timestamp: se cuentan como un solo report.
        let stamp = IOHIDValueGetTimeStamp(value)
        if stamp != lastStamp {
            lastStamp = stamp
            let nanos = Double(stamp) * Double(timebase.numer) / Double(timebase.denom)
            reportTimes.append(nanos / 1_000_000_000)
        }
    }
}
