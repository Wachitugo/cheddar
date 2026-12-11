import AppKit
import IOKit

@main
enum CheddarMain {
    static func main() {
        let args = CommandLine.arguments
        if args.contains("--list") { CLI.list(verbose: args.contains("--verbose") || args.contains("-v")) }
        if args.contains("--print") { CLI.printReadings() }
        if let index = args.firstIndex(of: "--measure-dpi") {
            let next = args.dropFirst(index + 1).first.flatMap(Double.init)
            CLI.measureDPI(centimeters: next ?? 10)
        }
        if args.contains("--check-updates") { CLI.checkUpdates() }
        if args.contains("--help") || args.contains("-h") { CLI.help() }

        let app = NSApplication.shared
        let delegate = AppDelegate()
        app.delegate = delegate
        app.setActivationPolicy(.accessory)
        app.run()
    }
}

/// Terminal mode, for diagnostics and for reporting new devices.
///
/// The CLI is intentionally **not** localized: its output is pasted into GitHub issues, and keeping it
/// in English makes reports uniform and searchable.
enum CLI {
    static func help() -> Never {
        print("""
        Cheddar — your gaming mouse battery and settings, in the macOS menu bar

        Usage: Cheddar [option]
          (no option)   Open the menu bar app
          --print       Read the battery of every supported mouse and keyboard and exit
          --list        List every connected HID collection (to report new mice and keyboards)
          --list --verbose
                        Also print each interface's report descriptor in hex
          --measure-dpi [cm]
                        Measure DPI: press Enter to start, move the mouse [cm] (default 10)
                        in a straight line and press Enter to finish. Requires
                        "Input Monitoring" for your terminal app.
          --help        Show this help
        """)
        exit(0)
    }

    /// Hidden from help: queries GitHub and prints the local and remote versions and whether an update exists.
    static func checkUpdates() -> Never {
        let current = UpdateChecker().currentVersion
        print("Local version:  \(current)")
        var request = URLRequest(url: UpdateChecker.endpoint, timeoutInterval: 10)
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        request.setValue("Cheddar/\(current)", forHTTPHeaderField: "User-Agent")
        URLSession(configuration: .ephemeral).dataTask(with: request) { data, response, error in
            if let error { print("Error: \(error.localizedDescription)"); exit(1) }
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            guard (200..<300).contains(code), let data, let release = try? ReleaseInfo.decode(data) else {
                print("Error: unexpected response from GitHub (HTTP \(code))"); exit(1)
            }
            print("Remote version: \(release.tagName)")
            if UpdateLogic.isUpdate(release, current: current) {
                print("Update available → \(release.macDownloadURL.absoluteString)")
            } else {
                print("You are up to date.")
            }
            exit(0)
        }.resume()
        RunLoop.main.run()
        exit(0)
    }

    static func list(verbose: Bool) -> Never {
        let manager = DeviceManager(includeExperimental: true)
        print("VID:PID    Page:Usage  Transport   Driver                 Product · Interface collections")
        for info in manager.allDevices() {
            let driver = DriverRegistry.driver(for: info, includeExperimental: true)
            let page = String(format: "%04X:%04X", info.usagePage, info.usage)
            let name = info.product.isEmpty ? "(unnamed)" : info.product
            let collections = info.usagePairs.map { String(format: "%04X:%04X", $0.page, $0.usage) }.joined(separator: ", ")
            print("\(info.vidPid.padding(toLength: 10, withPad: " ", startingAt: 0)) "
                + "\(page.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\(info.transport.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\((driver?.id ?? "-").padding(toLength: 22, withPad: " ", startingAt: 0)) \(name) · Collections: \(collections)")
            guard verbose, info.isPrimaryCollection else { continue }
            print(String(format: "           Location 0x%08X · reports in/out/feature %d/%d/%d",
                         info.locationID, info.maxInputReportSize, info.maxOutputReportSize, info.maxFeatureReportSize))
            if let descriptor = info.reportDescriptor {
                let hex = descriptor.map { String(format: "%02X", $0) }
                for start in stride(from: 0, to: hex.count, by: 32) {
                    print("           " + hex[start..<min(start + 32, hex.count)].joined(separator: " "))
                }
            } else {
                print("           (no ReportDescriptor)")
            }
        }
        exit(0)
    }

    static func measureDPI(centimeters: Double) -> Never {
        guard centimeters > 0 else { print("The distance must be greater than 0."); exit(2) }
        let mice = RawMouseMonitor.availableMice()
        print("Mice: " + (mice.isEmpty ? "(no external mouse; any mouse will be used)" : mice.map { "\($0.name) [\($0.vidPid)]" }.joined(separator: ", ")))
        print("Place a ruler next to the mouse. Press Enter to start…", terminator: "")
        _ = readLine()
        let monitor = RawMouseMonitor()
        guard monitor.start(targets: []) else {
            print("\nCould not read the mouse. Give your terminal app the \"Input Monitoring\" permission in")
            print("System Settings → Privacy & Security → Input Monitoring, then try again.")
            InputMonitoringAccess.request()
            exit(1)
        }
        print("Measuring: slide the mouse \(centimeters.formatted(.number.locale(Locale(identifier: "en_US")))) cm in a straight line and press Enter…", terminator: "")
        DispatchQueue.global().async {
            _ = readLine()
            DispatchQueue.main.async { CFRunLoopStop(CFRunLoopGetMain()) }
        }
        CFRunLoopRun()
        monitor.stop()
        let counts = DPIMath.dominantCounts(x: monitor.sumX, y: monitor.sumY)
        print("Counts: X = \(monitor.sumX), Y = \(monitor.sumY)")
        guard let dpi = DPIMath.dpi(counts: counts, distance: centimeters, unit: .centimeters) else {
            print("No movement was recorded.")
            exit(1)
        }
        print(String(format: "DPI ≈ %d (exact: %.0f)", DPIMath.rounded(dpi), dpi))
        exit(0)
    }

    static func printReadings() -> Never {
        let manager = DeviceManager(includeExperimental: true)
        let mice = manager.detect()
        guard !mice.isEmpty else {
            print("No supported device detected. Run with --list to see the HID devices.")
            exit(2)
        }
        var failures = 0
        for mouse in mice {
            if let line = mouse.cliUnsupportedLine {
                print(line)
                continue
            }
            let baseTag = "[\(mouse.driver.status.cliTitle)] \(mouse.name) (\(mouse.brand), \(mouse.info.vidPid))"
                + (mouse.kind != .mouse ? " · \(mouse.kind.cliTitle)" : "")
            HIDChannel.lastOpenResult = kIOReturnSuccess
            if let r = mouse.driver.read(mouse.info) {
                print(mouse.cliLine(r))
            } else {
                let tag = baseTag
                failures += 1
                if HIDChannel.lastOpenResult == kIOReturnNotPermitted {
                    print("\(tag): macOS did not allow opening the interface. Give the \"Input Monitoring\" permission to your terminal app (or to Cheddar).")
                } else {
                    print("\(tag): no response (device asleep or off?)")
                }
            }
        }
        exit(failures == mice.count ? 1 : 0)
    }
}
