// Pruebas de la ventana principal: ícono en el Dock, apertura al iniciar, badge y secciones.
import Foundation

extension DriverTests {
    static func mainWindowTests() {
        print("Ícono en el Dock")
        check(Settings(defaults: UserDefaults(suiteName: "cheddar-tests-dock-\(UUID())")!).dockIconMode == .always,
              "por defecto: Siempre")
        check(DockIconMode.allCases == [.always, .whileWindowOpen, .never], "orden: Siempre / Solo con la ventana / Nunca")
        check(DockPolicy.showsInDock(mode: .always, windowVisible: false), "Siempre: sigue en el Dock con la ventana cerrada")
        check(DockPolicy.showsInDock(mode: .always, windowVisible: true), "Siempre: en el Dock con la ventana abierta")
        check(DockPolicy.showsInDock(mode: .whileWindowOpen, windowVisible: true), "Solo con la ventana: aparece al abrirla")
        check(!DockPolicy.showsInDock(mode: .whileWindowOpen, windowVisible: false), "Solo con la ventana: sale al cerrarla")
        check(!DockPolicy.showsInDock(mode: .never, windowVisible: true), "Nunca: ni con la ventana abierta")
        check(!DockPolicy.showsInDock(mode: .never, windowVisible: false), "Nunca: solo barra de menú")

        print("Ventana principal al iniciar")
        let manual = SplashContext(enabled: true, launchedAsLoginItem: false, backgroundArgument: false,
                                   systemUptime: 3600, reduceMotion: false)
        check(DockPolicy.opensWindowAtLaunch(manual), "apertura manual → abre la ventana")
        var c = manual; c.enabled = false
        check(DockPolicy.opensWindowAtLaunch(c), "con la animación desactivada igual abre la ventana")
        c = manual; c.launchedAsLoginItem = true
        check(!DockPolicy.opensWindowAtLaunch(c), "ítem de inicio → no abre la ventana (solo Dock y barra)")
        c = manual; c.backgroundArgument = true
        check(!DockPolicy.opensWindowAtLaunch(c), "--background → no abre la ventana")
        c = manual; c.systemUptime = 30
        check(!DockPolicy.opensWindowAtLaunch(c), "recién encendida la Mac → no abre la ventana")

        print("Badge del Dock con batería baja")
        func badge(_ p: Int?, charging: Bool? = nil, enabled: Bool = true, inDock: Bool = true) -> String? {
            DockPolicy.badge(percent: p, charging: charging, threshold: 15, enabled: enabled, inDock: inDock)
        }
        check(badge(9) == "9%", "bajo el umbral → muestra el %")
        check(badge(15) == "15%", "justo en el umbral → muestra el %")
        check(badge(16) == nil, "sobre el umbral → sin badge")
        check(badge(9, charging: true) == nil, "cargando → sin badge")
        check(badge(nil) == nil, "sin lectura → sin badge")
        check(badge(9, enabled: false) == nil, "opción desactivada → sin badge")
        check(badge(9, inDock: false) == nil, "fuera del Dock → sin badge")

        print("Secciones de la ventana")
        check(MainSection.allCases == [.devices, .tools, .configuration, .preferences, .about], "orden de la barra lateral")
        check(MainSection.forKeyEquivalent(",") == .preferences, "⌘, → Preferencias")
        check(MainSection.forKeyEquivalent("d") == .tools, "⌘D → Herramientas")
        check(MainSection.forKeyEquivalent("o") == .devices, "⌘O → Dispositivos")
        check(MainSection.forKeyEquivalent("x") == nil, "atajo desconocido → nada")
        let router = MainRouter()
        check(router.section == .devices, "abre en Dispositivos")
        router.open(tool: .polling, vidPid: "3151:402D")
        check(router.section == .tools && router.tool == .polling && router.toolVidPid == "3151:402D",
              "Medir desde Configurar → Herramientas con el mouse preseleccionado")
        let token = router.toolToken
        router.open(tool: .dpi, vidPid: nil)
        check(router.toolToken != token && router.tool == .dpi && router.toolVidPid == nil, "cada apertura reinicia la herramienta")
        router.configure(mouseID: "abc")
        check(router.section == .configuration && router.configurationMouseID == "abc", "Configurar… → Configuración del mouse")
    }
}
