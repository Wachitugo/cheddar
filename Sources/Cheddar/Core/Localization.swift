import Foundation

/// Localization helpers.
///
/// The source language is **English**: every key is the English text itself, so a missing translation
/// falls back to readable English. Translations live in `Resources/<lang>.lproj/Localizable.strings`
/// (`es`, `pt-BR`, `zh-Hans`). `scripts/check-localization.sh` verifies that every `L("…")` key exists
/// in every language.
///
/// Keys with arguments only use `%@` placeholders (pass numbers already formatted as strings), which
/// keeps the format strings identical across languages and easy to validate. A literal percent sign in
/// a formatted key is written `%%`.
func L(_ key: String) -> String {
    Bundle.main.localizedString(forKey: key, value: key, table: nil)
}

func L(_ key: String, _ arguments: CVarArg...) -> String {
    String(format: L(key), locale: AppLanguage.locale, arguments: arguments)
}

/// UI language. "Automatic" follows the system; otherwise the choice is stored in the app's own
/// `AppleLanguages` default, which macOS reads at launch (so changing it requires a restart).
enum AppLanguage: String, CaseIterable, Identifiable {
    case automatic = ""
    case english = "en"
    case spanish = "es"
    case portuguese = "pt-BR"
    case chinese = "zh-Hans"

    var id: String { rawValue }

    /// Each language is shown in its own name so anyone can find theirs.
    var title: String {
        switch self {
        case .automatic: return L("Automatic (system)")
        case .english: return "English"
        case .spanish: return "Español"
        case .portuguese: return "Português (Brasil)"
        case .chinese: return "简体中文"
        }
    }

    private static let defaultsKey = "AppleLanguages"

    /// The language explicitly chosen in Cheddar's preferences (not the system's).
    static var selected: AppLanguage {
        get {
            guard let stored = UserDefaults.standard.persistentDomain(forName: Bundle.main.bundleIdentifier ?? "")?[defaultsKey] as? [String],
                  let first = stored.first else { return .automatic }
            return AppLanguage(rawValue: first) ?? .automatic
        }
        set {
            if newValue == .automatic {
                UserDefaults.standard.removeObject(forKey: defaultsKey)
            } else {
                UserDefaults.standard.set([newValue.rawValue], forKey: defaultsKey)
            }
        }
    }

    /// Locale matching the language the UI is actually shown in (for numbers and relative dates).
    static var locale: Locale {
        Locale(identifier: Bundle.main.preferredLocalizations.first ?? "en")
    }
}
