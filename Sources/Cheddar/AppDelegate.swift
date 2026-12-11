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
    private var cancellables = Set<AnyCancellable>()

    func applicationDidFinishLaunching(_ notification: Notification) {
        let menu = NSMenu()
        menu.delegate = self
        statusItem.menu = menu

        manager.onReading = { [weak self] mouse, reading in
            guard let self else { return }
            self.notifier.evaluate(mouseID: mouse.id, name: mouse.name, reading: reading,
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
    }

    // MARK: - Menú

    func menuNeedsUpdate(_ menu: NSMenu) {
        menu.removeAllItems()
        if manager.mice.isEmpty {
            menu.addItem(hosted(EmptyStateView()))
            let help = item("¿Tu mouse no aparece?", symbol: "questionmark.circle", key: "", action: #selector(reportDevice))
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
        menu.addItem(item("Actualizar ahora", symbol: "arrow.clockwise", key: "r", action: #selector(refresh)))
        menu.addItem(item("Medir DPI…", symbol: "ruler", key: "d", action: #selector(showMeasureDPI)))
        menu.addItem(item("Preferencias…", symbol: "gearshape", key: ",", action: #selector(showPreferences)))
        menu.addItem(.separator())
        let quit = NSMenuItem(title: "Salir", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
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
        if let primary {
            button.toolTip = "\(primary.name): " + (percent.map { "\($0)%" } ?? "sin lectura")
        } else {
            button.toolTip = "Cheddar: no hay mouses compatibles"
        }
    }

    // MARK: - Configuración por dispositivo

    private func showConfiguration(for mouse: DetectedMouse) {
        let window = configurationWindows[mouse.id] ?? {
            let view = ConfigurationView(mouse: mouse, settings: settings) { [weak self] in
                self?.openMeasureDPI(vidPid: mouse.info.vidPid)
            }
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = "Configurar \(mouse.name)"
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

    /// Crea la ventana cada vez: al cerrarla, la vista se destruye y el monitor HID se cierra.
    private func openMeasureDPI(vidPid: String?) {
        measureWindow?.close()
        let view = MeasureDPIView(settings: settings, preselectedVidPid: vidPid)
        let window = NSWindow(contentViewController: NSHostingController(rootView: view))
        window.title = "Medir DPI"
        window.styleMask = [.titled, .closable]
        window.isReleasedWhenClosed = false
        window.center()
        measureWindow = window
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    // MARK: - Preferencias

    @objc private func showPreferences() {
        if preferencesWindow == nil {
            let view = PreferencesView(settings: settings, manager: manager) { [weak self] in
                self?.notifier.requestAuthorization { granted in
                    if !granted { self?.settings.notifyLowBattery = false }
                }
            }
            let window = NSWindow(contentViewController: NSHostingController(rootView: view))
            window.title = "Preferencias de Cheddar"
            window.styleMask = [.titled, .closable]
            window.isReleasedWhenClosed = false
            window.center()
            preferencesWindow = window
        }
        NSApp.activate(ignoringOtherApps: true)
        preferencesWindow?.makeKeyAndOrderFront(nil)
    }
}
