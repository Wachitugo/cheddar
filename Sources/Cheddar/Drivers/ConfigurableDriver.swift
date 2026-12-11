import Foundation

// Arquitectura para la futura configuración de mouses (DPI, polling rate, botones…).
//
// IMPORTANTE: ningún driver implementa escritura todavía. Escribir comandos sin verificar
// en hardware puede desconfigurar el mouse, así que cada capacidad se habilitará solo
// cuando su protocolo esté capturado y probado (ver docs/ADDING_A_DRIVER.md).

/// Capacidades configurables que un driver puede declarar.
enum MouseCapability: String, CaseIterable, Identifiable {
    case dpiStages, pollingRate, buttonRemap, rgb, liftOffDistance, debounce
    case angleSnapping, rippleControl, motionSync, sleepTimer, profiles

    var id: String { rawValue }

    var title: String {
        switch self {
        case .dpiStages: return L("DPI levels")
        case .pollingRate: return L("Polling rate")
        case .buttonRemap: return L("Custom buttons")
        case .rgb: return L("RGB lighting")
        case .liftOffDistance: return L("Lift-off distance (LOD)")
        case .debounce: return L("Debounce")
        case .angleSnapping: return L("Angle snapping")
        case .rippleControl: return L("Ripple control")
        case .motionSync: return L("Motion sync")
        case .sleepTimer: return L("Sleep timer")
        case .profiles: return L("Profiles")
        }
    }
}

/// Acción asignable a un botón.
enum ButtonAction: Equatable {
    case leftClick, rightClick, middleClick, back, forward
    case dpiUp, dpiDown, dpiCycle
    case scrollUp, scrollDown
    case keyboard(modifiers: UInt8, keyCode: UInt8)
    case macro(index: Int)
    case disabled
}

struct ButtonMapping: Equatable, Identifiable {
    /// Índice físico del botón según el driver (0 = izquierdo).
    var button: Int
    var action: ButtonAction
    var id: Int { button }
}

struct RGBSettings: Equatable {
    enum Effect: String, CaseIterable { case off, staticColor, breathing, spectrum }
    var effect: Effect
    var red: UInt8, green: UInt8, blue: UInt8
    /// 0…100.
    var brightness: Int
    /// 0…100.
    var speed: Int
}

/// Configuración leída de un mouse. Todo es opcional: cada driver rellena lo que sabe leer.
struct MouseConfig: Equatable {
    var dpiStages: [Int]?
    var activeStage: Int?
    var pollingRateHz: Int?
    var supportedPollingRates: [Int]?
    var liftOffDistanceMM: Double?
    var debounceMs: Int?
    var angleSnapping: Bool?
    var rippleControl: Bool?
    var motionSync: Bool?
    var sleepTimerSeconds: Int?
    var activeProfile: Int?
    var profileCount: Int?
    var buttons: [ButtonMapping]?
    var rgb: RGBSettings?
}

/// Un cambio puntual a aplicar.
enum ConfigChange: Equatable {
    case dpiStages([Int], active: Int)
    case pollingRate(Int)
    case button(ButtonMapping)
    case rgb(RGBSettings)
    case liftOffDistance(Double)
    case debounce(Int)
    case angleSnapping(Bool)
    case rippleControl(Bool)
    case motionSync(Bool)
    case sleepTimer(Int)
    case activeProfile(Int)

    var capability: MouseCapability {
        switch self {
        case .dpiStages: return .dpiStages
        case .pollingRate: return .pollingRate
        case .button: return .buttonRemap
        case .rgb: return .rgb
        case .liftOffDistance: return .liftOffDistance
        case .debounce: return .debounce
        case .angleSnapping: return .angleSnapping
        case .rippleControl: return .rippleControl
        case .motionSync: return .motionSync
        case .sleepTimer: return .sleepTimer
        case .activeProfile: return .profiles
        }
    }
}

enum ConfigError: Error, Equatable {
    case unsupported(MouseCapability?)
    case deviceUnavailable
    case rejected(String)
}

/// Driver que además de la batería puede leer/escribir la configuración del mouse.
protocol ConfigurableDriver: BatteryDriver {
    /// Capacidades implementadas **y verificadas** para este dispositivo.
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability>
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig?
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws
}

extension ConfigurableDriver {
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability> { [] }
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig? { nil }
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws {
        throw ConfigError.unsupported(change.capability)
    }
}

extension DetectedMouse {
    /// Capacidades configurables del mouse (vacío si el driver solo lee batería).
    var capabilities: Set<MouseCapability> {
        (driver as? any ConfigurableDriver)?.capabilities(for: info) ?? []
    }
}
