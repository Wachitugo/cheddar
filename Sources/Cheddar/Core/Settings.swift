import Foundation

/// Estilo del ítem en la barra de menú.
enum IconStyle: String, CaseIterable, Identifiable {
    case mouseLevel, systemSymbol, textOnly
    var id: String { rawValue }
    var title: String {
        switch self {
        case .mouseLevel: return "Mouse con nivel"
        case .systemSymbol: return "Símbolo del sistema"
        case .textOnly: return "Solo texto"
        }
    }
}

/// Preferencias del usuario, persistidas en `UserDefaults`.
final class Settings: ObservableObject {
    static let shared = Settings()
    static let refreshOptions: [(seconds: Int, title: String)] = [
        (30, "30 segundos"), (60, "1 minuto"), (120, "2 minutos"), (300, "5 minutos"),
    ]

    private let defaults: UserDefaults

    @Published var refreshInterval: Int { didSet { defaults.set(refreshInterval, forKey: Keys.refreshInterval) } }
    @Published var showPercentage: Bool { didSet { defaults.set(showPercentage, forKey: Keys.showPercentage) } }
    @Published var iconStyle: IconStyle { didSet { defaults.set(iconStyle.rawValue, forKey: Keys.iconStyle) } }
    @Published var lowThreshold: Int { didSet { defaults.set(lowThreshold, forKey: Keys.lowThreshold) } }
    @Published var notifyLowBattery: Bool { didSet { defaults.set(notifyLowBattery, forKey: Keys.notifyLowBattery) } }
    @Published var enableExperimental: Bool { didSet { defaults.set(enableExperimental, forKey: Keys.enableExperimental) } }
    /// Id del mouse que se muestra en la barra; vacío = automático.
    @Published var primaryMouseID: String { didSet { defaults.set(primaryMouseID, forKey: Keys.primaryMouseID) } }
    /// Último DPI medido por mouse (clave `VID:PID`).
    @Published var measuredDPI: [String: Int] { didSet { defaults.set(measuredDPI, forKey: Keys.measuredDPI) } }

    init(defaults: UserDefaults = .standard) {
        self.defaults = defaults
        defaults.register(defaults: [
            Keys.refreshInterval: 60,
            Keys.showPercentage: true,
            Keys.iconStyle: IconStyle.mouseLevel.rawValue,
            Keys.lowThreshold: 15,
            Keys.notifyLowBattery: false,
            Keys.enableExperimental: true,
            Keys.primaryMouseID: "",
        ])
        refreshInterval = defaults.integer(forKey: Keys.refreshInterval)
        showPercentage = defaults.bool(forKey: Keys.showPercentage)
        iconStyle = IconStyle(rawValue: defaults.string(forKey: Keys.iconStyle) ?? "") ?? .mouseLevel
        lowThreshold = defaults.integer(forKey: Keys.lowThreshold)
        notifyLowBattery = defaults.bool(forKey: Keys.notifyLowBattery)
        enableExperimental = defaults.bool(forKey: Keys.enableExperimental)
        primaryMouseID = defaults.string(forKey: Keys.primaryMouseID) ?? ""
        measuredDPI = (defaults.dictionary(forKey: Keys.measuredDPI) as? [String: Int]) ?? [:]
    }

    /// Nivel visual para un porcentaje según el umbral configurado.
    func level(for percent: Int) -> BatteryLevel {
        if percent <= lowThreshold { return .critical }
        if percent <= lowThreshold * 2 { return .low }
        return .normal
    }

    private enum Keys {
        static let refreshInterval = "refreshInterval"
        static let showPercentage = "showPercentage"
        static let iconStyle = "iconStyle"
        static let lowThreshold = "lowThreshold"
        static let notifyLowBattery = "notifyLowBattery"
        static let enableExperimental = "enableExperimental"
        static let primaryMouseID = "primaryMouseID"
        static let measuredDPI = "measuredDPI"
    }
}

enum BatteryLevel { case normal, low, critical }
