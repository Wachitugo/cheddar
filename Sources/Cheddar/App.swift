import AppKit

@main
enum CheddarMain {
    static func main() {
        let args = CommandLine.arguments
        if args.contains("--list") { CLI.list() }
        if args.contains("--print") { CLI.printReadings() }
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
          --help        Muestra esta ayuda
        """)
        exit(0)
    }

    static func list() -> Never {
        let manager = DeviceManager(includeExperimental: true)
        print("VID:PID    Página:Uso  Transporte  Driver                 Producto")
        for info in manager.allDevices() {
            let driver = DriverRegistry.driver(for: info, includeExperimental: true)
            let page = String(format: "%04X:%04X", info.usagePage, info.usage)
            let name = info.product.isEmpty ? "(sin nombre)" : info.product
            print("\(info.vidPid.padding(toLength: 10, withPad: " ", startingAt: 0)) "
                + "\(page.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\(info.transport.padding(toLength: 11, withPad: " ", startingAt: 0)) "
                + "\((driver?.id ?? "-").padding(toLength: 22, withPad: " ", startingAt: 0)) \(name)")
        }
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
            if let r = mouse.driver.read(mouse.info) {
                let charging = r.charging == true ? " · cargando" : ""
                let model = r.deviceName.map { " · \($0)" } ?? ""
                print("\(tag): \(r.percent)%\(charging)\(model)")
            } else {
                failures += 1
                print("\(tag): sin respuesta (¿mouse dormido o apagado?)")
            }
        }
        exit(failures == mice.count ? 1 : 0)
    }
}
