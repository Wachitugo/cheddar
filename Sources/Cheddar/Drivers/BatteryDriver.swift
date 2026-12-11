import Foundation
import IOKit.hid

/// Un driver sabe reconocer una colección HID de una marca y consultar su batería.
///
/// Regla del proyecto: los drivers son **solo lectura**. Pueden enviar consultas de estado,
/// pero nunca comandos que cambien la configuración del mouse.
protocol BatteryDriver {
    /// Identificador estable (se usa en ids y logs).
    var id: String { get }
    var displayName: String { get }
    var brand: String { get }
    var status: DriverStatus { get }

    /// `true` si esta colección HID es la que el driver usa para leer la batería.
    func matches(_ info: HIDDeviceInfo) -> Bool

    /// Consulta la batería. Bloquea (hasta unos segundos): llamar fuera del hilo principal.
    func read(_ info: HIDDeviceInfo) -> BatteryReading?

    /// Nombre de modelo conocido para este dispositivo (p. ej. a partir del PID), si lo hay.
    func modelName(for info: HIDDeviceInfo) -> String?

    /// Ajustes de hardware cuyo protocolo está documentado por otros proyectos pero
    /// **no verificado** en Cheddar (solo informativo: no se escriben).
    var documentedCapabilities: Set<MouseCapability> { get }
}

extension BatteryDriver {
    func modelName(for info: HIDDeviceInfo) -> String? { nil }
    var documentedCapabilities: Set<MouseCapability> { [] }
}

/// Lista de drivers en orden de prioridad (el primero que coincide gana).
enum DriverRegistry {
    static let all: [any BatteryDriver] = [
        RongyuanDriver.verified,
        AjazzCompxDriver(),
        AjazzXctechDriver(),
        AttackSharkDriver(),
        LogitechHIDPPDriver(),
        RazerDriver(),
        SteelSeriesDriver(),
        HyperXDriver(),
        SinowealthDriver.glorious,
        SinowealthDriver.lamzuMayaX,
        SinowealthDriver.wlmouse,
        SinowealthDriver.gwolves,
        VaxeeDriver(),
        ZowieDriver(),
        FinalmouseDriver(),
        KeychronDriver(),
        NinjutsoDriver(),
        DarmosharkDriver(),
        RongyuanDriver.others,
    ] + Report08Driver.all.map { $0 as any BatteryDriver }
      + CompxDriver.all.map { $0 as any BatteryDriver } + [
        GenericHIDBatteryDriver(),
    ]

    static func driver(for info: HIDDeviceInfo, includeExperimental: Bool) -> (any BatteryDriver)? {
        all.first { (includeExperimental || $0.status == .verified) && $0.matches(info) }
    }
}
