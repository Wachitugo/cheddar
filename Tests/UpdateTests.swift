// Pruebas del aviso de actualizaciones (sin red).
import Foundation

extension DriverTests {
    static func updateTests() {
        print("Actualizaciones: versiones")
        func v(_ s: String) -> SemanticVersion { SemanticVersion(s)! }
        check(v("1.10.0") > v("1.9.0"), "1.10.0 > 1.9.0")
        check(v("v1.2.0") == v("1.2.0") && v("1.2") == v("1.2.0"), "prefijo v y versión corta")
        check(v("1.2.0-beta") < v("1.2.0"), "1.2.0-beta < 1.2.0")
        check(v("1.2.0-beta.2") < v("1.2.0-beta.10") && v("1.2.0-alpha") < v("1.2.0-beta"), "orden de prereleases")
        check(v("2.0.0") > v("1.99.99") && !(v("1.1.0") < v("1.1.0")), "mayor y comparación estricta")
        check(SemanticVersion("hola") == nil && SemanticVersion("1..2") == nil, "texto inválido = nil")

        print("Actualizaciones: release de GitHub")
        let json = """
        {"tag_name":"v1.2.0","name":"Cheddar 1.2.0","body":"### Added\\n- Aviso de **actualizaciones**",
         "html_url":"https://github.com/Wachitugo/cheddar/releases/tag/v1.2.0","draft":false,"prerelease":false,
         "published_at":"2026-12-10T12:00:00Z",
         "assets":[{"name":"Cheddar-macOS.zip","browser_download_url":"https://example.com/Cheddar-macOS.zip"},
                   {"name":"Cheddar.dmg","browser_download_url":"https://example.com/Cheddar.dmg"},
                   {"name":"Cheddar-Windows.zip","browser_download_url":"https://example.com/Cheddar-Windows.zip"}]}
        """
        let release = try? ReleaseInfo.decode(Data(json.utf8))
        check(release?.version == v("1.2.0") && release?.publishedAt != nil, "decodifica tag y fecha")
        check(release?.macDownloadURL.absoluteString == "https://example.com/Cheddar.dmg", "elige Cheddar.dmg")
        if let release {
            check(UpdateLogic.isUpdate(release, current: "1.1.0"), "1.1.0 → hay actualización")
            check(!UpdateLogic.isUpdate(release, current: "1.2.0"), "misma versión → no")
            check(!UpdateLogic.isUpdate(release, current: "1.3.0"), "local más nueva → no")
            check(!UpdateLogic.isUpdate(release, current: "1.1.0", skipped: "1.2.0"), "versión omitida → no")
            check(UpdateLogic.isUpdate(release, current: "1.2.0-beta"), "beta local → la final es actualización")
        }

        let noDmg = json.replacingOccurrences(of: "\"Cheddar.dmg\"", with: "\"notes.txt\"")
        check((try? ReleaseInfo.decode(Data(noDmg.utf8)))?.macDownloadURL.absoluteString == "https://example.com/Cheddar-macOS.zip",
              "sin dmg → zip de macOS")
        let bare = #"{"tag_name":"v1.2.0","html_url":"https://github.com/x","draft":false,"prerelease":false,"assets":[]}"#
        check((try? ReleaseInfo.decode(Data(bare.utf8)))?.macDownloadURL.absoluteString == "https://github.com/x",
              "sin assets → página del release")
        let pre = json.replacingOccurrences(of: "\"prerelease\":false", with: "\"prerelease\":true")
        if let preRelease = try? ReleaseInfo.decode(Data(pre.utf8)) {
            check(!UpdateLogic.isUpdate(preRelease, current: "1.1.0"), "prerelease ignorada")
        }

        print("Actualizaciones: notas")
        let lines = ReleaseNotesView.parse("## [1.2.0]\n\n### Added\n- Uno\n  - Sub\nTexto")
        check(lines.count == 5, "títulos, viñetas anidadas y párrafos (\(lines.count) líneas)")
    }
}
