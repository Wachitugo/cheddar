import Foundation

// MARK: - Lógica pura (testeable sin red)

/// Versión semántica `MAJOR.MINOR.PATCH[-prerelease]`, comparada como dice semver.org.
struct SemanticVersion: Comparable, CustomStringConvertible {
    let numbers: [Int]
    let prerelease: [String]

    /// Acepta "1.2.3", "v1.2.3", "1.2" y "1.2.3-beta.1". `nil` si no es una versión.
    init?(_ string: String) {
        var text = string.trimmingCharacters(in: .whitespaces)
        if text.first == "v" || text.first == "V" { text.removeFirst() }
        text = String(text.split(separator: "+", maxSplits: 1).first ?? "") // sin metadatos de build
        let parts = text.split(separator: "-", maxSplits: 1)
        guard let core = parts.first, !core.isEmpty else { return nil }
        let numbers = core.split(separator: ".", omittingEmptySubsequences: false).map { Int($0) }
        guard !numbers.isEmpty, numbers.count <= 4, numbers.allSatisfy({ $0 != nil && $0! >= 0 }) else { return nil }
        self.numbers = numbers.map { $0! } + Array(repeating: 0, count: max(0, 3 - numbers.count))
        self.prerelease = parts.count > 1 ? parts[1].split(separator: ".").map(String.init) : []
    }

    var isPrerelease: Bool { !prerelease.isEmpty }

    var description: String {
        numbers.map(String.init).joined(separator: ".") + (prerelease.isEmpty ? "" : "-" + prerelease.joined(separator: "."))
    }

    static func == (lhs: Self, rhs: Self) -> Bool { !(lhs < rhs) && !(rhs < lhs) }

    static func < (lhs: Self, rhs: Self) -> Bool {
        let count = max(lhs.numbers.count, rhs.numbers.count)
        for i in 0..<count {
            let a = i < lhs.numbers.count ? lhs.numbers[i] : 0
            let b = i < rhs.numbers.count ? rhs.numbers[i] : 0
            if a != b { return a < b }
        }
        // Una prerelease es menor que la versión final (1.2.0-beta < 1.2.0).
        switch (lhs.prerelease.isEmpty, rhs.prerelease.isEmpty) {
        case (true, true): return false
        case (false, true): return true
        case (true, false): return false
        default: break
        }
        for (a, b) in zip(lhs.prerelease, rhs.prerelease) where a != b {
            switch (Int(a), Int(b)) {
            case let (x?, y?): return x < y
            case (.some, nil): return true    // los identificadores numéricos van antes
            case (nil, .some): return false
            default: return a < b
            }
        }
        return lhs.prerelease.count < rhs.prerelease.count
    }
}

/// Release de GitHub (solo los campos que usamos).
struct ReleaseInfo: Decodable, Equatable {
    struct Asset: Decodable, Equatable {
        let name: String
        let browserDownloadURL: URL
        enum CodingKeys: String, CodingKey { case name, browserDownloadURL = "browser_download_url" }
    }

    let tagName: String
    let name: String?
    let body: String?
    let htmlURL: URL
    let draft: Bool
    let prerelease: Bool
    let publishedAt: Date?
    let assets: [Asset]

    enum CodingKeys: String, CodingKey {
        case tagName = "tag_name", name, body, htmlURL = "html_url", draft, prerelease
        case publishedAt = "published_at", assets
    }

    var version: SemanticVersion? { SemanticVersion(tagName) }

    /// Enlace de descarga para macOS: el `.dmg` si existe, si no el zip de macOS, si no la página del release.
    var macDownloadURL: URL {
        let lowered = assets.map { ($0, $0.name.lowercased()) }
        if let dmg = lowered.first(where: { $0.1 == "cheddar.dmg" }) ?? lowered.first(where: { $0.1.hasSuffix(".dmg") }) {
            return dmg.0.browserDownloadURL
        }
        if let zip = lowered.first(where: { $0.1.contains("macos") && $0.1.hasSuffix(".zip") }) {
            return zip.0.browserDownloadURL
        }
        return htmlURL
    }

    static func decode(_ data: Data) throws -> ReleaseInfo {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .iso8601
        return try decoder.decode(ReleaseInfo.self, from: data)
    }
}

enum UpdateLogic {
    /// `true` si `release` es una versión final más nueva que `current` y no fue omitida.
    static func isUpdate(_ release: ReleaseInfo, current: String, skipped: String? = nil) -> Bool {
        guard !release.draft, !release.prerelease,
              let remote = release.version, !remote.isPrerelease,
              let local = SemanticVersion(current), local < remote else { return false }
        if let skipped, let skippedVersion = SemanticVersion(skipped), skippedVersion == remote { return false }
        return true
    }
}

// MARK: - Comprobación en la app

/// Busca versiones nuevas en GitHub Releases. Solo consulta `api.github.com`;
/// no envía datos del usuario ni de sus mouses.
final class UpdateChecker: ObservableObject {
    enum Status: Equatable {
        case idle
        case checking
        case upToDate
        case available(ReleaseInfo)
        case failed(String)
    }

    static let endpoint = URL(string: "https://api.github.com/repos/Wachitugo/cheddar/releases/latest")!
    static let interval: TimeInterval = 24 * 60 * 60

    @Published private(set) var status: Status = .idle
    @Published private(set) var lastCheck: Date?
    /// Release más nueva disponible (se mantiene aunque el usuario elija "Más tarde").
    @Published private(set) var available: ReleaseInfo?

    let currentVersion: String
    private let defaults: UserDefaults
    private let session: URLSession

    var skippedVersion: String? {
        get { defaults.string(forKey: Keys.skipped) }
        set { defaults.set(newValue, forKey: Keys.skipped) }
    }

    /// Última versión que ya se notificó con una notificación del sistema.
    var notifiedVersion: String? {
        get { defaults.string(forKey: Keys.notified) }
        set { defaults.set(newValue, forKey: Keys.notified) }
    }

    init(currentVersion: String = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0.0.0",
         defaults: UserDefaults = .standard) {
        self.currentVersion = currentVersion
        self.defaults = defaults
        let config = URLSessionConfiguration.ephemeral
        config.timeoutIntervalForRequest = 10
        config.timeoutIntervalForResource = 15
        config.httpCookieStorage = nil
        config.urlCache = nil
        self.session = URLSession(configuration: config)
        self.lastCheck = defaults.object(forKey: Keys.lastCheck) as? Date
    }

    /// `true` si ya pasó el intervalo desde la última comprobación.
    var isDue: Bool { lastCheck.map { Date().timeIntervalSince($0) >= Self.interval } ?? true }

    /// Consulta GitHub. `manual` = el usuario pulsó "Buscar": ignora la versión omitida.
    func check(manual: Bool = false, completion: ((Status) -> Void)? = nil) {
        if status == .checking { return }
        status = .checking
        var request = URLRequest(url: Self.endpoint)
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        request.setValue("Cheddar/\(currentVersion)", forHTTPHeaderField: "User-Agent")
        request.setValue("2022-11-28", forHTTPHeaderField: "X-GitHub-Api-Version")

        session.dataTask(with: request) { [weak self] data, response, error in
            guard let self else { return }
            let result: Status
            if let error {
                result = .failed(Self.friendly(error))
            } else if let http = response as? HTTPURLResponse, http.statusCode == 404 {
                result = .upToDate // todavía no hay releases publicadas
            } else if let http = response as? HTTPURLResponse, !(200..<300).contains(http.statusCode) {
                result = .failed(http.statusCode == 403 || http.statusCode == 429
                                 ? "GitHub limitó las consultas por un rato. Inténtalo más tarde."
                                 : "GitHub respondió con un error (\(http.statusCode)).")
            } else if let data, let release = try? ReleaseInfo.decode(data) {
                let skipped = manual ? nil : self.skippedVersion
                result = UpdateLogic.isUpdate(release, current: self.currentVersion, skipped: skipped)
                    ? .available(release) : .upToDate
            } else {
                result = .failed("No se pudo leer la respuesta de GitHub.")
            }
            DispatchQueue.main.async {
                self.status = result
                if case .failed = result {} else {
                    self.lastCheck = Date()
                    self.defaults.set(self.lastCheck, forKey: Keys.lastCheck)
                }
                switch result {
                case .available(let release): self.available = release
                case .upToDate: self.available = nil
                default: break
                }
                completion?(result)
            }
        }.resume()
    }

    /// "Omitir esta versión": no volver a avisar de ella automáticamente.
    func skip(_ release: ReleaseInfo) {
        skippedVersion = release.version?.description ?? release.tagName
        available = nil
        status = .upToDate
    }

    private static func friendly(_ error: Error) -> String {
        let code = (error as? URLError)?.code
        switch code {
        case .notConnectedToInternet?, .networkConnectionLost?: return "Sin conexión a internet."
        case .timedOut?: return "GitHub tardó demasiado en responder."
        default: return "No se pudo conectar con GitHub."
        }
    }

    private enum Keys {
        static let lastCheck = "updates.lastCheck"
        static let skipped = "updates.skippedVersion"
        static let notified = "updates.notifiedVersion"
    }
}
