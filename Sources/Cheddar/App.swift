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

/// Modo terminal, útil para diagnosticar y para reportar dispositivos nuevos.
enum CLI {
    static func help() -> Never {
        print("""
        Cheddar — la batería y configuración de tu mouse gaming, en la barra de menú de macOS

        Uso: Cheddar [opción]
          (sin opción)  Abre la app en la barra de menú
          --print       Lee la batería de todos los mouses compatibles y sale
          --list        Lista todas las colecciones HID conectadas (para reportar mouses nuevos)
          --list --verbose
                        Además imprime el report descriptor de cada interfaz en hexadecimal
          --measure-dpi [cm]
                        Mide el DPI: Enter para empezar, mueve el mouse [cm] (10 por defecto)
                        en línea recta y Enter para terminar. Requiere «Monitoreo de entrada»
                        para la app de terminal.
          --help        Muestra esta ayuda
        """)
        exit(0)
    }

    /// Oculto en la ayuda: consulta GitHub e imprime la versión local, la remota y si hay actualización.
    static func checkUpdates() -> Never {
        let current = UpdateChecker().currentVersion
        print("Versión local:  \(current)")
        var request = URLRequest(url: UpdateChecker.endpoint, timeoutInterval: 10)
        request.setValue("application/vnd.github+json", forHTTPHeaderField: "Accept")
        request.setValue("Cheddar/\(current)", forHTTPHeaderField: "User-Agent")
        URLSession(configuration: .ephemeral).dataTask(with: request) { data, response, error in
            if let error { print("Error: \(error.localizedDescription)"); exit(1) }
            let code = (response as? HTTPURLResponse)?.statusCode ?? 0
            guard (200..<300).contains(code), let data, let release = try? ReleaseInfo.decode(data) else {
                print("Error: respuesta inesperada de GitHub (HTTP \(code))"); exit(1)
            }
            print("Versión remota: \(release.tagName)")
            if UpdateLogic.isUpdate(release, current: current) {
                print("Hay una actualización → \(release.macDownloadURL.absoluteString)")
            } else {
                print("Estás al día.")
            }
            exit(0)
        }.resume()
        RunLoop.main.run()
        exit(0)
    }

    static func list(verbose: Bool) -> Never {
        let manager = DeviceManager(includeExperimental: true)
        print("VID:PID    Página:Uso  Transporte  Driver                 Producto · Colecciones de la interfaz")
        for info in manager.allDevices() {
            let driver = DriverRegistry.driver(for: info, includeExperimental: true)
            let page = String(format: "%04X:%04X", info.usagePage, info.usage)
            let name = info.product.isEmpty ? "(sin nombre)" : info.product
            let collections = info.usagePairs.map { String(format: "%04X:%04X", $0.page, $0.usage) }.joined(separator: ", ")
            print("\(info.vidPid.padding(toLength: 10, withPad: " ", startingAt: 0)) "
                + "\(page.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\(info.transport.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\((driver?.id ?? "-").padding(toLength: 22, withPad: " ", startingAt: 0)) \(name) · Colecciones: \(collections)")
            guard verbose, info.isPrimaryCollection else { continue }
            print(String(format: "           Location 0x%08X · reports in/out/feature %d/%d/%d",
                         info.locationID, info.maxInputReportSize, info.maxOutputReportSize, info.maxFeatureReportSize))
            if let descriptor = info.reportDescriptor {
                let hex = descriptor.map { String(format: "%02X", $0) }
                for start in stride(from: 0, to: hex.count, by: 32) {
                    print("           " + hex[start..<min(start + 32, hex.count)].joined(separator: " "))
                }
            } else {
                print("           (sin ReportDescriptor)")
            }
        }
        exit(0)
    }

    static func measureDPI(centimeters: Double) -> Never {
        guard centimeters > 0 else { print("La distancia debe ser mayor que 0."); exit(2) }
        let mice = RawMouseMonitor.availableMice()
        print("Mouses: " + (mice.isEmpty ? "(ninguno externo; se usará cualquier mouse)" : mice.map { "\($0.name) [\($0.vidPid)]" }.joined(separator: ", ")))
        print("Pon una regla junto al mouse. Pulsa Enter para empezar…", terminator: "")
        _ = readLine()
        let monitor = RawMouseMonitor()
        guard monitor.start(targets: []) else {
            print("\nNo se pudo leer el mouse. Da el permiso «Monitoreo de entrada» a tu app de terminal en")
            print("Ajustes del Sistema → Privacidad y seguridad → Monitoreo de entrada, y vuelve a intentarlo.")
            InputMonitoringAccess.request()
            exit(1)
        }
        print("Midiendo: desliza el mouse \(centimeters.formatted()) cm en línea recta y pulsa Enter…", terminator: "")
        DispatchQueue.global().async {
            _ = readLine()
            DispatchQueue.main.async { CFRunLoopStop(CFRunLoopGetMain()) }
        }
        CFRunLoopRun()
        monitor.stop()
        let counts = DPIMath.dominantCounts(x: monitor.sumX, y: monitor.sumY)
        print("Cuentas: X = \(monitor.sumX), Y = \(monitor.sumY)")
        guard let dpi = DPIMath.dpi(counts: counts, distance: centimeters, unit: .centimeters) else {
            print("No se registró movimiento.")
            exit(1)
        }
        print(String(format: "DPI ≈ %d (exacto: %.0f)", DPIMath.rounded(dpi), dpi))
        exit(0)
    }

    static func printReadings() -> Never {
        let manager = DeviceManager(includeExperimental: true)
        let mice = manager.detect()
        guard !mice.isEmpty else {
            print("No se detectó ningún mouse compatible. Ejecuta con --list para ver los dispositivos HID.")
            exit(2)
        }
        var failures = 0
        for mouse in mice {
            let tag = "[\(mouse.driver.status.title)] \(mouse.name) (\(mouse.brand), \(mouse.info.vidPid))"
            HIDChannel.lastOpenResult = kIOReturnSuccess
            if let r = mouse.driver.read(mouse.info) {
                let charging = r.charging == true ? " · cargando" : ""
                let model = r.deviceName.map { " · \($0)" } ?? ""
                print("\(tag): \(r.percent)%\(charging)\(model)")
            } else {
                failures += 1
                if HIDChannel.lastOpenResult == kIOReturnNotPermitted {
                    print("\(tag): macOS no permitió abrir la interfaz. Da el permiso «Monitoreo de entrada» a tu app de terminal (o a Cheddar).")
                } else {
                    print("\(tag): sin respuesta (¿mouse dormido o apagado?)")
                }
            }
        }
        exit(failures == mice.count ? 1 : 0)
    }
}
