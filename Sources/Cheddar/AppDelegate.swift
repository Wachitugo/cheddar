import AppKit
import Combine
import SwiftUI

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    private let statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
    private let settings = Settings.shared
    private lazy var manager = DeviceManager(includeExperimental: settings.enableExperimental)
    private let notifier = Notifier()
    private var timer: Timer?
    private var preferencesWindow: NSWindow?
    private var configurationWindows: [String: NSWindow] = [:]
    private var measureWindow: NSWindow?
    private let pointer = PointerController()
    private let tap = EventTapController()
    private lazy var softwareActions = SoftwareSettingsActions(
        measureDPI: { [weak self] in self?.openMeasureDPI(vidPid: $0) },
        measurePolling: { [weak self] in self?.openMeasurePolling(vidPid: $0) },
        reset: { [weak self] in self?.resetSoftwareSettings() })
    private var cancellables = Set<AnyCancellable>()
    private let updates = UpdateChecker()
    private var updateTimer: Timer?
    private var updateWindow: NSWindow?
    private var splash: SplashController?

    func applicationDidFinishLaunching(_ notification: Notification) {
        // Read before anything else: the launch Apple Event is only available during this call.
        let launchedAsLoginItem = Self.launchedAsLoginItem()

        let menu = NSMenu()
        menu.delegate = self
        statusItem.menu = menu

        manager.onReading = { [weak self] mouse, reading in
            guard let self else { return }
            self.notifier.evaluate(mouseID: mouse.id, name: reading.deviceName ?? mouse.name, reading: reading,
                                   threshold: self.settings.lowThreshold, enabled: self.settings.notifyLowBattery)
        }
        manager.start()
        scheduleTimer()

        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(refresh), name: NSWorkspace.didWakeNotification, object: nil)

        settings.$refreshInterval.dropFirst().receive(on: RunLoop.main)
            .sink { [weak self] _ in self?.scheduleTimer() }.store(in: &cancellables)
        settings.$enableExperimental.dropFirst().receive(on: RunLoop.main)
            .sink { [weak self] in self?.manager.includeExperimental = $0 }.store(in: &cancellables)
        settings.objectWillChange.merge(with: manager.objectWillChange).receive(on: RunLoop.main)
            .sink { [weak self] _ in DispatchQueue.main.async { self?.render() } }.store(in: &cancellables)
        render()
        setUpSoftwareSettings()
        setUpUpdates()
        showSplashIfNeeded(launchedAsLoginItem: launchedAsLoginItem)
    }

    /// Reopening Cheddar (double-click in Finder, Spotlight) must not replay the splash.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool { false }

    /// Los ajustes por software solo rigen mientras Cheddar está abierto.
    func applicationWillTerminate(_ notification: Notification) {
        if settings.pointerOverride { pointer.restore(systemAcceleration: settings.savedSystemAcceleration) }
    }

    // MARK: - Menú

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        if let release = updates.available {
            let version = release.version?.description ?? release.tagName
            let update = item(L("Update available: v%@", version), symbol: "sparkles", key: "", action: #selector(showUpdateWindow))
            update.attributedTitle = NSAttributedString(
                string: L("🎉 Update available: v%@", version),
                attributes: [.font: NSFont.systemFont(ofSize: NSFont.systemFontSize, weight: .semibold)])
            update.image = nil
            menu.addItem(update)
            menu.addItem(.separator())
        }
        if manager.mice.isEmpty {
            menu.addItem(hosted(EmptyStateView()))
            let help = item(L("Mouse not listed?"), symbol: "questionmark.circle", key: "", action: #selector(reportDevice))
            menu.addItem(help)
        } else {
            for mouse in manager.mice {
                let card = LiveMouseCard(manager: manager, settings: settings, mouseID: mouse.id) { [weak self, weak menu] mouse in
                    menu?.cancelTracking()
                    DispatchQueue.main.async { self?.showConfiguration(for: mouse) }
                }
                menu.addItem(hosted(card))
            }
        }
        menu.addItem(.separator())
        menu.addItem(item(L("Refresh now"), symbol: "arrow.clockwise", key: "r", action: #selector(refresh)))
        menu.addItem(item(L("Measure DPI…"), symbol: "ruler", key: "d", action: #selector(showMeasureDPI)))
        menu.addItem(item(L("Preferences…"), symbol: "gearshape", key: ",", action: #selector(showPreferences)))
        menu.addItem(item(L("Check for Updates…"), symbol: "arrow.down.circle", key: "", action: #selector(checkForUpdatesManually)))
        menu.addItem(.separator())
        let quit = NSMenuItem(title: L("Quit Cheddar"), action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        quit.image = NSImage(systemSymbolName: "xmark.square", accessibilityDescription: nil)
        menu.addItem(quit)
    }

    func menuWillOpen(_ menu: NSMenu) { refresh() }

    private func hosted<V: View>(_ view: V) -> NSMenuItem {
        let menuItem = NSMenuItem()
        let host = NSHostingView(rootView: view)
        host.frame.size = host.fittingSize
        menuItem.view = host
        return menuItem
    }

    private func item(_ title: String, symbol: String, key: String, action: Selector) -> NSMenuItem {
        let menuItem = NSMenuItem(title: title, action: action, keyEquivalent: key)
        menuItem.target = self
        menuItem.image = NSImage(systemSymbolName: symbol, accessibilityDescription: nil)
        return menuItem
    }

    // MARK: - Lectura

    private func scheduleTimer() {
        timer?.invalidate()
        timer = Timer.scheduledTimer(withTimeInterval: TimeInterval(settings.refreshInterval), repeats: true) {
            [weak self] _ in self?.refresh()
        }
        timer?.tolerance = 5
    }

    @objc private func refresh() { manager.refresh() }

    @objc private func reportDevice() { NSWorkspace.shared.open(AppLinks.newDevice) }

    // MARK: - Barra de menú

    private func render() {
        guard let button = statusItem.button else { return }
        let primary = manager.primaryMouse(preferredID: settings.primaryMouseID)
        let state = primary.flatMap { manager.states[$0.id] } ?? MouseState()
        let percent = state.percent
        let critical = percent.map { settings.level(for: $0) == .critical } ?? false
        let color: NSColor? = (critical && state.charging != true) ? .systemRed : nil

        button.image = StatusIcon.image(style: settings.iconStyle, percent: percent, color: color)
        button.imagePosition = .imageLeading

        let showText = settings.showPercentage || settings.iconStyle == .textOnly || percent == nil
        var text = showText ? (percent.map { "\($0)%" } ?? "--") : ""
        if state.charging == true && showText { text += "⚡︎" }
        if showText && button.image != nil { text = " " + text }
        var attributes: [NSAttributedString.Key: Any] = [
            .font: NSFont.monospacedDigitSystemFont(ofSize: 12, weight: .medium),
            .baselineOffset: 0.5,
        ]
        if let color { attributes[.foregroundColor] = color }
        button.attributedTitle = NSAttributedString(string: text, attributes: attributes)
        button.alphaValue = state.stale ? 0.6 : 1
        if updates.available != nil, let image = button.image {
            button.image = StatusIcon.withUpdateBadge(image)
        }
        if let primary {
            button.toolTip = "\(primary.displayName(manager.states[primary.id])): " + (percent.map { "\($0)%" } ?? L("no reading"))
        } else {
            button.toolTip = L("Cheddar: no supported mice")
        }
    }

    // MARK: - Animación de inicio

    /// `true` when macOS opened Cheddar as a login item (the "open application" Apple Event carries
    /// `keyAELaunchedAsLogInItem`). Not every macOS version tags `SMAppService` launches, so
    /// `SplashPolicy` also treats launches right after boot as login launches.
    private static func launchedAsLoginItem() -> Bool {
        guard let event = NSAppleEventManager.shared().currentAppleEvent,
              event.eventID == AEEventID(kAEOpenApplication) else { return false }
        return event.paramDescriptor(forKeyword: AEKeyword(keyAEPropData))?.enumCodeValue == OSType(keyAELaunchedAsLogInItem)
    }

    private func showSplashIfNeeded(launchedAsLoginItem: Bool) {
        let context = SplashContext(
            enabled: settings.showLaunchAnimation,
            launchedAsLoginItem: launchedAsLoginItem,
            backgroundArgument: CommandLine.arguments.contains("--background"),
            systemUptime: ProcessInfo.processInfo.systemUptime,
            reduceMotion: NSWorkspace.shared.accessibilityDisplayShouldReduceMotion)
        let mode = SplashPolicy.mode(for: context)
        guard mode != .none else { return }
        let splash = SplashController(mode: mode, status: { [weak self] in self?.splashStatus() ?? .none }) { [weak self] in
            self?.splash = nil
            if mode == .full { self?.flashStatusItem() }
        }
        self.splash = splash
        splash.show()
    }

    private func splashStatus() -> SplashStatus {
        guard let primary = manager.primaryMouse(preferredID: settings.primaryMouseID) else { return .none }
        guard let percent = manager.states[primary.id]?.percent else { return .searching }
        return .reading(name: SplashStatus.shortName(primary.name, brand: primary.brand), percent: percent)
    }

    /// After the splash: highlight the menu bar item twice so the user sees where Cheddar lives.
    private func flashStatusItem() {
        guard let button = statusItem.button else { return }
        for (index, on) in [true, false, true, false].enumerated() {
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.05 + Double(index) * 0.16) { button.highlight(on) }
        }
    }

    // MARK: - Configuración por dispositivo

    private func showConfiguration(for mouse: DetectedMouse) {
        let window = configurationWindows[mouse.id] ?? {
            let view = ConfigurationView(mouse: mouse, settings: settings, tap: tap, actions: softwareActions)
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = L("Configure %@", mouse.displayName(manager.states[mouse.id]))
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            configurationWindows[mouse.id] = window
            return window
        }()
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    // MARK: - Medir DPI

    @objc private func showMeasureDPI() { openMeasureDPI(vidPid: nil) }

    private func openMeasureDPI(vidPid: String?) {
        showMeasureWindow(MeasureDPIView(settings: settings, preselectedVidPid: vidPid), title: L("Measure DPI"))
    }

    private func openMeasurePolling(vidPid: String?) {
        showMeasureWindow(MeasurePollingView(settings: settings, preselectedVidPid: vidPid), title: L("Measure polling rate"))
    }

    /// Crea la ventana cada vez: al cerrarla, la vista se destruye y el monitor HID se cierra.
    private func showMeasureWindow<V: View>(_ view: V, title: String) {
        measureWindow?.close()
        let window = NSWindow(contentViewController: NSHostingController(rootView: view))
        window.title = title
        window.styleMask = [.titled, .closable]
        window.isReleasedWhenClosed = false
        window.center()
        measureWindow = window
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    // MARK: - Ajustes por software

    private func setUpSoftwareSettings() {
        tap.update(settings.tapConfig)
        applyPointer()
        // Cualquier cambio de ajustes: reconfigurar el tap y el puntero (con un pequeño retardo
        // para no reaplicar 60 veces por segundo mientras se arrastra un slider).
        settings.objectWillChange.debounce(for: .milliseconds(150), scheduler: RunLoop.main)
            .sink { [weak self] _ in
                guard let self else { return }
                self.tap.update(self.settings.tapConfig)
                self.applyPointer()
            }.store(in: &cancellables)
        // Mouse conectado en caliente: aplicarle también los ajustes del puntero.
        manager.$mice.dropFirst().receive(on: RunLoop.main)
            .sink { [weak self] _ in self?.applyPointer() }.store(in: &cancellables)
    }

    private func applyPointer() {
        guard settings.pointerOverride else { return }
        if settings.savedSystemAcceleration == nil {
            settings.savedSystemAcceleration = pointer.currentAcceleration() ?? 0.6875
        }
        pointer.apply(disableAcceleration: settings.disableAcceleration,
                      acceleration: settings.pointerAcceleration, sensitivity: settings.pointerSensitivity)
    }

    private func resetSoftwareSettings() {
        if settings.pointerOverride || settings.savedSystemAcceleration != nil {
            pointer.restore(systemAcceleration: settings.savedSystemAcceleration)
        }
        settings.resetSoftwareSettings()
        settings.savedSystemAcceleration = nil
        tap.update(settings.tapConfig)
    }

    // MARK: - Actualizaciones

    private func setUpUpdates() {
        updates.$available.receive(on: RunLoop.main)
            .sink { [weak self] _ in DispatchQueue.main.async { self?.render() } }.store(in: &cancellables)
        // Primera comprobación con retraso, para no competir con el arranque.
        DispatchQueue.main.asyncAfter(deadline: .now() + 10) { [weak self] in self?.automaticUpdateCheck(force: true) }
        updateTimer = Timer.scheduledTimer(withTimeInterval: 60 * 60, repeats: true) { [weak self] _ in
            self?.automaticUpdateCheck(force: false)
        }
        updateTimer?.tolerance = 300
        NSWorkspace.shared.notificationCenter.addObserver(
            self, selector: #selector(wakeUpdateCheck), name: NSWorkspace.didWakeNotification, object: nil)
    }

    @objc private func wakeUpdateCheck() { automaticUpdateCheck(force: false) }

    /// Comprobación automática: al iniciar, y luego cuando hayan pasado 24 h.
    private func automaticUpdateCheck(force: Bool) {
        guard settings.checkForUpdates, force || updates.isDue else { return }
        updates.check { [weak self] status in
            guard let self, case .available(let release) = status else { return }
            let version = release.version?.description ?? release.tagName
            if self.updates.notifiedVersion != version {
                self.updates.notifiedVersion = version
                self.notifier.notifyUpdate(version: version)
            }
        }
    }

    @objc private func checkForUpdatesManually() {
        updates.check(manual: true) { [weak self] status in
            guard let self else { return }
            switch status {
            case .available: self.showUpdateWindow()
            case .upToDate:
                self.alert(L("You're up to date"), L("You have the latest version of Cheddar (v%@).", self.updates.currentVersion))
            case .failed(let message):
                self.alert(L("Couldn't check for updates"), message + " " + L("Please try again later."))
            default: break
            }
        }
    }

    @objc private func showUpdateWindow() {
        guard let release = updates.available else { return }
        updateWindow?.close()
        let view = UpdateView(
            release: release, currentVersion: updates.currentVersion,
            onDownload: { [weak self] in
                NSWorkspace.shared.open(release.macDownloadURL)
                self?.updateWindow?.close()
            },
            onLater: { [weak self] in self?.updateWindow?.close() },
            onSkip: { [weak self] in
                self?.updates.skip(release)
                self?.updateWindow?.close()
            })
        let window = NSWindow(contentViewController: NSHostingController(rootView: view))
        window.title = L("Cheddar Update")
        window.styleMask = [.titled, .closable]
        window.isReleasedWhenClosed = false
        window.center()
        updateWindow = window
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    private func alert(_ title: String, _ message: String) {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = message
        alert.runModal()
    }

    // MARK: - Preferencias

    @objc private func showPreferences() {
        if preferencesWindow == nil {
            let view = PreferencesView(settings: settings, manager: manager, tap: tap, actions: softwareActions,
                                       updates: updates,
                                       onCheckUpdates: { [weak self] in self?.checkForUpdatesManually() }) { [weak self] in
                self?.notifier.requestAuthorization { granted in
                    if !granted { self?.settings.notifyLowBattery = false }
                }
            }
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = L("Cheddar Preferences")
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            preferencesWindow = window
        }
        NSApp.activate(ignoringOtherApps: true)
        preferencesWindow?.makeKeyAndOrderFront(nil)
    }
}
