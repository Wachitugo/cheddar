import Foundation

/// "Keep in Dock": macOS only keeps an app's icon after it quits if the app is pinned in
/// `com.apple.dock` → `persistent-apps`. Cheddar only touches that list when the user asks
/// (Preferences → General → Dock, or the one-time banner in Devices).
///
/// The list logic is pure (unit-tested in `Tests/MainWindowTests.swift`); `DockPinStore` does the I/O.
enum DockPin {
    typealias Tile = [String: Any]

    /// `true` if any tile points to the app (same bundle path, or same bundle identifier).
    static func isPinned(_ apps: [Tile], bundleURL: URL, bundleID: String) -> Bool {
        apps.contains { matches($0, bundleURL: bundleURL, bundleID: bundleID) }
    }

    /// The list with a tile for the app appended (unchanged if it's already there).
    static func adding(to apps: [Tile], bundleURL: URL, bundleID: String) -> [Tile] {
        isPinned(apps, bundleURL: bundleURL, bundleID: bundleID) ? apps : apps + [tile(bundleURL: bundleURL)]
    }

    /// The list without the app's tiles.
    static func removing(from apps: [Tile], bundleURL: URL, bundleID: String) -> [Tile] {
        apps.filter { !matches($0, bundleURL: bundleURL, bundleID: bundleID) }
    }

    /// The same tile the Dock writes for "Options → Keep in Dock".
    static func tile(bundleURL: URL) -> Tile {
        let url = bundleURL.standardizedFileURL.absoluteString
        return [
            "tile-type": "file-tile",
            "tile-data": [
                "file-data": ["_CFURLString": url.hasSuffix("/") ? url : url + "/", "_CFURLStringType": 15],
            ] as [String: Any],
        ]
    }

    private static func matches(_ tile: Tile, bundleURL: URL, bundleID: String) -> Bool {
        guard let data = tile["tile-data"] as? [String: Any] else { return false }
        if let id = data["bundle-identifier"] as? String, id.caseInsensitiveCompare(bundleID) == .orderedSame {
            return true
        }
        guard let file = data["file-data"] as? [String: Any], let string = file["_CFURLString"] as? String else {
            return false
        }
        let type = file["_CFURLStringType"] as? Int ?? 15
        let url = type == 0 ? URL(fileURLWithPath: string) : URL(string: string)
        return url.map(normalizedPath) == normalizedPath(bundleURL)
    }

    private static func normalizedPath(_ url: URL) -> String {
        var path = url.standardizedFileURL.path
        while path.count > 1 && path.hasSuffix("/") { path.removeLast() }
        return path.lowercased()
    }
}

/// Reads and writes the Dock's `persistent-apps` and restarts the Dock so it picks up the change.
enum DockPinStore {
    private static let domain = "com.apple.dock" as CFString
    private static let key = "persistent-apps" as CFString

    static var bundleURL: URL { Bundle.main.bundleURL }
    static var bundleID: String { Bundle.main.bundleIdentifier ?? "io.github.wachitugo.cheddar" }

    static func persistentApps() -> [DockPin.Tile] {
        CFPreferencesAppSynchronize(domain)
        return CFPreferencesCopyAppValue(key, domain) as? [DockPin.Tile] ?? []
    }

    static var isPinned: Bool { DockPin.isPinned(persistentApps(), bundleURL: bundleURL, bundleID: bundleID) }

    /// Pins Cheddar and reloads the Dock (it disappears for about a second).
    static func pin() { write(DockPin.adding(to: persistentApps(), bundleURL: bundleURL, bundleID: bundleID)) }

    /// Unpins Cheddar and reloads the Dock.
    static func unpin() { write(DockPin.removing(from: persistentApps(), bundleURL: bundleURL, bundleID: bundleID)) }

    private static func write(_ apps: [DockPin.Tile]) {
        CFPreferencesSetAppValue(key, apps as CFArray, domain)
        CFPreferencesAppSynchronize(domain)
        let killall = Process()
        killall.executableURL = URL(fileURLWithPath: "/usr/bin/killall")
        killall.arguments = ["Dock"]
        try? killall.run()
    }
}
