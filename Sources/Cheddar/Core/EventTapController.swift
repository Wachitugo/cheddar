import AppKit
import ApplicationServices
import Combine

/// Configuración que necesita el event tap (copia inmutable, segura para el callback).
struct TapConfig: Equatable {
    var buttonsEnabled = false
    var bindings: [Int: ButtonBinding] = [:]
    var scroll = ScrollOptions()

    var needsTap: Bool { buttonsEnabled || !scroll.isIdentity }
}

/// Un único `CGEventTap` para los botones y el scroll por software.
///
/// - Requiere el permiso de **Accesibilidad**; se pide solo cuando el usuario activa un ajuste.
/// - Si algo falla, el evento pasa sin cambios (nunca se bloquea el mouse).
/// - Si macOS desactiva el tap por timeout, se reactiva; si se revoca el permiso, se apaga.
final class EventTapController: ObservableObject {
    enum State { case off, needsPermission, active }

    @Published private(set) var state: State = .off
    private(set) var config = TapConfig()

    private var tap: CFMachPort?
    private var source: CFRunLoopSource?
    private var permissionTimer: Timer?
    /// Botones cuyo "down" se consumió, para consumir también su "up".
    private var swallowed = Set<Int64>()

    static var isTrusted: Bool { AXIsProcessTrusted() }

    /// Muestra el aviso del sistema para conceder Accesibilidad.
    static func requestTrust() {
        let key = kAXTrustedCheckOptionPrompt.takeUnretainedValue() as String
        _ = AXIsProcessTrustedWithOptions([key: true] as CFDictionary)
    }

    static let accessibilitySettingsURL =
        URL(string: "x-apple.systempreferences:com.apple.preference.security?Privacy_Accessibility")!

    func update(_ newConfig: TapConfig) {
        config = newConfig
        reconcile()
    }

    private func reconcile() {
        guard config.needsTap else {
            stopTap()
            permissionTimer?.invalidate(); permissionTimer = nil
            state = .off
            return
        }
        if permissionTimer == nil {
            permissionTimer = Timer.scheduledTimer(withTimeInterval: 3, repeats: true) { [weak self] _ in self?.reconcile() }
        }
        guard Self.isTrusted else {
            stopTap()
            state = .needsPermission
            return
        }
        if tap == nil { startTap() }
        state = tap == nil ? .needsPermission : .active
    }

    private func startTap() {
        let mask: CGEventMask = (1 << CGEventType.otherMouseDown.rawValue) | (1 << CGEventType.otherMouseUp.rawValue)
            | (1 << CGEventType.scrollWheel.rawValue)
        let refcon = Unmanaged.passUnretained(self).toOpaque()
        guard let tap = CGEvent.tapCreate(tap: .cgSessionEventTap, place: .headInsertEventTap, options: .defaultTap,
                                          eventsOfInterest: mask, callback: { _, type, event, refcon in
            guard let refcon else { return Unmanaged.passUnretained(event) }
            let controller = Unmanaged<EventTapController>.fromOpaque(refcon).takeUnretainedValue()
            return controller.handle(type: type, event: event)
        }, userInfo: refcon) else { return }
        let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        self.tap = tap
        self.source = source
    }

    private func stopTap() {
        if let tap { CGEvent.tapEnable(tap: tap, enable: false); CFMachPortInvalidate(tap) }
        if let source { CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes) }
        tap = nil
        source = nil
        swallowed.removeAll()
    }

    // MARK: - Callback (hilo principal)

    private func handle(type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        switch type {
        case .tapDisabledByTimeout, .tapDisabledByUserInput:
            if let tap { CGEvent.tapEnable(tap: tap, enable: true) }
            return Unmanaged.passUnretained(event)
        case .otherMouseDown, .otherMouseUp:
            return handleButton(type: type, event: event)
        case .scrollWheel:
            handleScroll(event)
            return Unmanaged.passUnretained(event)
        default:
            return Unmanaged.passUnretained(event)
        }
    }

    private func handleButton(type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        let button = event.getIntegerValueField(.mouseEventButtonNumber)
        if type == .otherMouseUp {
            return swallowed.remove(button) != nil ? nil : Unmanaged.passUnretained(event)
        }
        guard config.buttonsEnabled, let binding = ButtonMapper.binding(forButton: button, in: config.bindings) else {
            return Unmanaged.passUnretained(event)
        }
        swallowed.insert(button)
        DispatchQueue.main.async { ButtonActionPerformer.perform(binding) }
        return nil
    }

    private func handleScroll(_ event: CGEvent) {
        let options = config.scroll
        // Solo la rueda del mouse (eventos discretos); el trackpad y Magic Mouse son continuos.
        guard !options.isIdentity, event.getIntegerValueField(.scrollWheelEventIsContinuous) == 0 else { return }
        let axes: [(CGEventField, CGEventField, CGEventField)] = [
            (.scrollWheelEventDeltaAxis1, .scrollWheelEventFixedPtDeltaAxis1, .scrollWheelEventPointDeltaAxis1),
            (.scrollWheelEventDeltaAxis2, .scrollWheelEventFixedPtDeltaAxis2, .scrollWheelEventPointDeltaAxis2),
        ]
        for (linesField, fixedField, pointField) in axes {
            let delta = ScrollDelta(lines: event.getIntegerValueField(linesField),
                                    fixed: event.getDoubleValueField(fixedField),
                                    point: event.getIntegerValueField(pointField))
            let out = ScrollTransform.apply(delta, options: options)
            guard out != delta else { continue }
            event.setIntegerValueField(linesField, value: out.lines)
            event.setDoubleValueField(fixedField, value: out.fixed)
            event.setIntegerValueField(pointField, value: out.point)
        }
    }
}

/// Ejecuta las acciones de los botones (fuera del callback del tap).
enum ButtonActionPerformer {
    static func perform(_ binding: ButtonBinding) {
        switch binding.action {
        case .systemDefault, .disabled:
            return
        case .missionControl:
            openSystemApp(["/System/Applications/Mission Control.app"])
        case .showDesktop:
            openSystemApp(["/System/Applications/Mission Control.app"], arguments: ["1"])
        case .launchpad:
            openSystemApp(["/System/Applications/Launchpad.app", "/System/Applications/Apps.app"])
        case .back, .forward, .appSwitcher, .customShortcut:
            guard let stroke = binding.keyStroke else { return }
            postKey(stroke.keyCode, flags: stroke.flags)
        }
    }

    static func postKey(_ keyCode: UInt16, flags: CGEventFlags) {
        let source = CGEventSource(stateID: .hidSystemState)
        for down in [true, false] {
            guard let event = CGEvent(keyboardEventSource: source, virtualKey: keyCode, keyDown: down) else { continue }
            event.flags = flags
            event.post(tap: .cghidEventTap)
        }
    }

    private static func openSystemApp(_ candidates: [String], arguments: [String] = []) {
        guard let path = candidates.first(where: { FileManager.default.fileExists(atPath: $0) }) else { return }
        let configuration = NSWorkspace.OpenConfiguration()
        configuration.arguments = arguments
        configuration.activates = true
        NSWorkspace.shared.openApplication(at: URL(fileURLWithPath: path), configuration: configuration)
    }
}
