import Foundation
import IOKit.hid
import IOKit.hidsystem

/// Aceleración y sensibilidad del puntero para los mouses (no el trackpad), aplicadas con
/// `IOHIDEventSystemClient` / `IOHIDServiceClientSetProperty` (API pública de IOKit, mismo
/// mecanismo que usa macOS para su preferencia de velocidad del mouse).
///
/// Guarda los valores originales antes del primer cambio para poder restablecerlos.
final class PointerController {
    private let client = IOHIDEventSystemClientCreateSimpleClient(kCFAllocatorDefault)
    private static let accelerationKeys = ["HIDMouseAcceleration", kIOHIDPointerAccelerationKey]
    private static let resolutionKey = "HIDPointerResolution"

    /// Servicios de mouse (los que macOS acelera con la curva de mouse, no la de trackpad).
    func mouseServices() -> [IOHIDServiceClient] {
        let services = ((IOHIDEventSystemClientCopyServices(client) as NSArray?) ?? []).map { $0 as! IOHIDServiceClient }
        return services.filter { service in
            guard IOHIDServiceClientConformsTo(service, UInt32(kHIDPage_GenericDesktop), UInt32(kHIDUsage_GD_Mouse)) != 0
            else { return false }
            let type = IOHIDServiceClientCopyProperty(service, kIOHIDPointerAccelerationTypeKey as CFString) as? String
            return type == nil || type == kIOHIDMouseAccelerationType
        }
    }

    /// Aceleración actual del sistema para mouses (escala de macOS, 0…3), si se puede leer.
    func currentAcceleration() -> Double? {
        for service in mouseServices() {
            if let value = IOHIDServiceClientCopyProperty(service, "HIDMouseAcceleration" as CFString) as? Int {
                return PointerMath.double(fromFixed: value)
            }
        }
        return nil
    }

    /// Aplica la configuración. Devuelve cuántos mouses se actualizaron.
    @discardableResult
    func apply(disableAcceleration: Bool, acceleration: Double, sensitivity: Double) -> Int {
        let accel = disableAcceleration ? PointerMath.disabledAcceleration : PointerMath.fixed(acceleration)
        let resolution = PointerMath.resolution(forSensitivity: sensitivity)
        var updated = 0
        for service in mouseServices() {
            var ok = true
            for key in Self.accelerationKeys {
                ok = IOHIDServiceClientSetProperty(service, key as CFString, accel as CFNumber) && ok
            }
            _ = IOHIDServiceClientSetProperty(service, Self.resolutionKey as CFString, resolution as CFNumber)
            if ok { updated += 1 }
        }
        return updated
    }

    /// Restablece la aceleración guardada (o la de fábrica de macOS) y la resolución por defecto.
    func restore(systemAcceleration: Double?) {
        let accel = PointerMath.fixed(systemAcceleration ?? 0.6875)
        for service in mouseServices() {
            for key in Self.accelerationKeys {
                _ = IOHIDServiceClientSetProperty(service, key as CFString, accel as CFNumber)
            }
            _ = IOHIDServiceClientSetProperty(service, Self.resolutionKey as CFString, PointerMath.defaultResolution as CFNumber)
        }
    }
}
