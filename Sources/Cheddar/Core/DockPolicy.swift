import Foundation

/// Preferences → General → "Dock icon".
enum DockIconMode: String, CaseIterable, Identifiable {
    /// Only while the main window is open (default): closing it (or ⌘Q) takes Cheddar out of the
    /// Dock and it keeps running in the menu bar.
    case whileWindowOpen
    /// Always in the Dock, even with the window closed.
    case always
    /// Never in the Dock: menu bar only, like Cheddar 1.2.
    case never

    var id: String { rawValue }

    var title: String {
        switch self {
        case .whileWindowOpen: return L("Only while the window is open (default)")
        case .always: return L("Always")
        case .never: return L("Never")
        }
    }
}

/// Sections of the main window, in sidebar order.
enum MainSection: String, CaseIterable, Identifiable, Hashable {
    case devices, tools, configuration, preferences, about

    var id: String { rawValue }

    var title: String {
        switch self {
        case .devices: return L("Devices")
        case .tools: return L("Tools")
        case .configuration: return L("Mouse configuration")
        case .preferences: return L("Preferences")
        case .about: return L("About")
        }
    }

    var symbol: String {
        switch self {
        case .devices: return "computermouse"
        case .tools: return "ruler"
        case .configuration: return "slider.horizontal.3"
        case .preferences: return "gearshape"
        case .about: return "info.circle"
        }
    }

    /// Menu bar / app menu shortcut that opens the window at this section.
    var keyEquivalent: String? {
        switch self {
        case .devices: return "o"
        case .tools: return "d"
        case .preferences: return ","
        case .configuration, .about: return nil
        }
    }

    /// Section a menu shortcut routes to (`⌘O` → Devices, `⌘D` → Tools, `⌘,` → Preferences).
    static func forKeyEquivalent(_ key: String) -> MainSection? {
        allCases.first { $0.keyEquivalent == key }
    }
}

/// Pure rules for the Dock icon and the main window (unit-tested in `Tests/MainWindowTests.swift`).
enum DockPolicy {
    /// `true` → `.regular` (icon in the Dock and app menus), `false` → `.accessory` (menu bar only).
    static func showsInDock(mode: DockIconMode, windowVisible: Bool) -> Bool {
        switch mode {
        case .always: return true
        case .whileWindowOpen: return windowVisible
        case .never: return false
        }
    }

    /// The main window opens by itself only when the user launched Cheddar by hand — never at login
    /// or with `--background`. Same login heuristic as the splash (see `SplashPolicy`).
    static func opensWindowAtLaunch(_ context: SplashContext) -> Bool {
        !context.launchedAsLoginItem && !context.backgroundArgument
            && context.systemUptime >= SplashPolicy.loginUptimeThreshold
    }

    /// Dock badge: the primary mouse's percentage, only when it's at or below the low battery
    /// threshold and not charging. `nil` clears the badge.
    static func badge(percent: Int?, charging: Bool?, threshold: Int, enabled: Bool, inDock: Bool) -> String? {
        guard enabled, inDock, let percent, charging != true, percent <= threshold else { return nil }
        return "\(percent)%"
    }
}

/// Where a quit request came from.
enum QuitSource: Equatable {
    /// Cheddar → Quit Cheddar or ⌘Q (no Apple Event).
    case appMenu
    /// Dock → Quit.
    case dock
    /// "Quit Cheddar" in the menu bar menu: always really quits.
    case menuBarMenu
    /// Log out, restart or shut down.
    case system
    /// Another app or script (installers, `osascript … quit`): always really quits.
    case otherApp
}

/// Pure rules for ⌘Q (unit-tested in `Tests/MainWindowTests.swift`).
enum QuitPolicy {
    /// `false` → close the windows and keep running in the menu bar.
    static func shouldTerminate(_ source: QuitSource, keepInMenuBar: Bool) -> Bool {
        switch source {
        case .appMenu, .dock: return !keepInMenuBar
        case .menuBarMenu, .system, .otherApp: return true
        }
    }

    /// Classifies a quit Apple Event (`nil` = no event: the app menu or ⌘Q).
    /// - Parameters:
    ///   - hasQuitReason: the event carries `keyAEQuitReason` (log out, restart, shut down).
    ///   - senderBundleID: bundle identifier of the process that sent it.
    static func source(isQuitEvent: Bool, hasQuitReason: Bool, senderBundleID: String?, poweringOff: Bool) -> QuitSource {
        if poweringOff || hasQuitReason { return .system }
        guard isQuitEvent else { return .appMenu }
        switch senderBundleID {
        case "com.apple.dock": return .dock
        case "com.apple.loginwindow": return .system
        default: return .otherApp
        }
    }
}
