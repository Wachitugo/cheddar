import AppKit
import SwiftUI

/// Acciones que la vista de ajustes por software delega en la app.
struct SoftwareSettingsActions {
    var measureDPI: (String?) -> Void = { _ in }
    var measurePolling: (String?) -> Void = { _ in }
    /// Restaura los valores del sistema y los ajustes por defecto.
    var reset: () -> Void = {}
}

/// "Ajustes de Cheddar": funcionan con cualquier mouse porque se aplican en macOS,
/// sin usar el protocolo del fabricante.
struct SoftwareSettingsView: View {
    @ObservedObject var settings: Settings
    @ObservedObject var tap: EventTapController
    var actions: SoftwareSettingsActions
    /// Si se indica, se muestran las mediciones de este mouse.
    var vidPid: String?

    @State private var confirmReset = false

    var body: some View {
        Form {
            Section {
                Text(L("They work with any mouse because they're applied by macOS, without the manufacturer's software. They apply while Cheddar is open."))
                    .font(.callout).foregroundStyle(.secondary)
                    .fixedSize(horizontal: false, vertical: true)
            }
            if tap.state == .needsPermission {
                Section { AccessibilityBanner { tap.update(settings.tapConfig) } }
            }
            measurements
            pointer
            buttons
            scroll
            Section {
                Button(L("Restore system defaults"), role: .destructive) { confirmReset = true }
                    .confirmationDialog(L("Restore the software settings?"), isPresented: $confirmReset) {
                        Button(L("Restore"), role: .destructive, action: actions.reset)
                    } message: {
                        Text(L("Pointer acceleration goes back to its previous value and button and scroll changes are turned off."))
                    }
            }
        }
        .formStyle(.grouped)
    }

    // MARK: - Secciones

    private var measurements: some View {
        Section {
            HStack {
                Label("DPI", systemImage: "ruler")
                Spacer()
                Text(vidPid.flatMap { settings.measuredDPI[$0] }.map { L("%@ DPI measured", "\($0)") } ?? "—")
                    .monospacedDigit().foregroundStyle(.secondary)
                Button(L("Measure…")) { actions.measureDPI(vidPid) }
            }
            HStack {
                Label(L("Polling rate"), systemImage: "waveform.path.ecg")
                Spacer()
                Text(vidPid.flatMap { settings.measuredPollingHz[$0] }.map { L("%@ Hz measured", "\($0)") } ?? "—")
                    .monospacedDigit().foregroundStyle(.secondary)
                Button(L("Measure…")) { actions.measurePolling(vidPid) }
            }
        } header: {
            Text(L("Measurements"))
        } footer: {
            Text(L("They only measure; they don't change the mouse. They ask for the “Input Monitoring” permission when used."))
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var pointer: some View {
        Section {
            Toggle(L("Turn off acceleration (1:1 movement, great for games)"), isOn: Binding(
                get: { settings.pointerOverride && settings.disableAcceleration },
                set: { settings.pointerOverride = true; settings.disableAcceleration = $0 }))
            LabeledSlider(title: L("Acceleration"), value: Binding(
                get: { settings.pointerAcceleration },
                set: { settings.pointerOverride = true; settings.pointerAcceleration = $0 }),
                range: 0...3, step: 0.125, format: "%.2f")
                .disabled(settings.disableAcceleration)
            LabeledSlider(title: L("Sensitivity"), value: Binding(
                get: { settings.pointerSensitivity },
                set: { settings.pointerOverride = true; settings.pointerSensitivity = $0 }),
                range: 0.25...4, step: 0.05, format: "×%.2f")
        } header: {
            Text(L("Pointer"))
        } footer: {
            Text(L("Applies to every mouse (not the trackpad). With acceleration off, the pointer always moves the same amount per sensor count. Sensitivity changes the resolution macOS assumes for the mouse; on some models it may have no effect, in which case change the mouse's DPI."))
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var buttons: some View {
        Section {
            Toggle(L("Customize buttons"), isOn: Binding(
                get: { settings.buttonRemapEnabled },
                set: { settings.buttonRemapEnabled = $0; if $0 && !EventTapController.isTrusted { EventTapController.requestTrust() } }))
            ForEach(ExtraButton.allCases) { button in
                ButtonBindingRow(button: button, binding: Binding(
                    get: { settings.buttonBindings[button.rawValue] ?? button.defaultBinding },
                    set: { settings.buttonBindings[button.rawValue] = $0 }))
            }
            .disabled(!settings.buttonRemapEnabled)
        } header: {
            Text(L("Buttons"))
        } footer: {
            Text(L("Applies to every mouse: macOS doesn't reliably report which mouse sent each click. Left and right clicks are never changed. Requires the “Accessibility” permission."))
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var scroll: some View {
        Section {
            Toggle(L("Reverse direction on the mouse only"), isOn: binding(\.scrollInvertMouse))
            LabeledSlider(title: L("Scroll speed"), value: binding(\.scrollSpeed), range: 0.5...5, step: 0.25, format: "×%.2f")
                .disabled(settings.scrollLinear)
            Toggle(L("Linear scrolling (no smoothing or acceleration)"), isOn: binding(\.scrollLinear))
            Stepper(L("Lines per wheel click: %@", "\(settings.scrollLines)"), value: binding(\.scrollLines), in: 1...12)
                .disabled(!settings.scrollLinear)
        } header: {
            Text(L("Scroll"))
        } footer: {
            Text(L("Only affects the mouse wheel: the trackpad and Magic Mouse keep their behavior. Requires the “Accessibility” permission."))
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    /// Binding que además pide Accesibilidad la primera vez que se activa un ajuste de scroll.
    private func binding<T>(_ keyPath: ReferenceWritableKeyPath<Settings, T>) -> Binding<T> {
        Binding(get: { settings[keyPath: keyPath] }, set: {
            settings[keyPath: keyPath] = $0
            if !settings.scrollOptions.isIdentity && !EventTapController.isTrusted { EventTapController.requestTrust() }
        })
    }
}

private struct LabeledSlider: View {
    let title: String
    @Binding var value: Double
    let range: ClosedRange<Double>
    let step: Double
    let format: String

    var body: some View {
        VStack(alignment: .leading) {
            HStack {
                Text(title)
                Spacer()
                Text(String(format: format, value)).monospacedDigit().foregroundStyle(.secondary)
            }
            Slider(value: $value, in: range, step: step)
        }
    }
}

private struct ButtonBindingRow: View {
    let button: ExtraButton
    @Binding var binding: ButtonBinding

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            Picker(button.title, selection: Binding(get: { binding.action }, set: { binding.action = $0 })) {
                ForEach(SoftwareButtonAction.allCases) { Text($0.title).tag($0) }
            }
            if binding.action == .customShortcut {
                HStack {
                    Text(L("Shortcut")).foregroundStyle(.secondary)
                    Spacer()
                    ShortcutRecorder(shortcut: $binding.shortcut)
                }
            }
        }
    }
}

/// Graba un atajo de teclado: clic y luego pulsar la combinación (Esc cancela).
struct ShortcutRecorder: View {
    @Binding var shortcut: KeyShortcut?
    @State private var recording = false
    @State private var monitor: Any?

    var body: some View {
        Button(recording ? L("Press the shortcut…") : (shortcut?.display ?? L("Record shortcut"))) {
            recording ? stop() : start()
        }
        .onDisappear(perform: stop)
    }

    private func start() {
        recording = true
        monitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { event in
            defer { stop() }
            if event.keyCode == 53 { return nil }  // Esc
            shortcut = Self.shortcut(from: event)
            return nil
        }
    }

    private func stop() {
        if let monitor { NSEvent.removeMonitor(monitor) }
        monitor = nil
        recording = false
    }

    static func shortcut(from event: NSEvent) -> KeyShortcut {
        let flags = event.modifierFlags
        var cg: UInt64 = 0
        var symbols = ""
        if flags.contains(.control) { cg |= CGEventFlags.maskControl.rawValue; symbols += "⌃" }
        if flags.contains(.option) { cg |= CGEventFlags.maskAlternate.rawValue; symbols += "⌥" }
        if flags.contains(.shift) { cg |= CGEventFlags.maskShift.rawValue; symbols += "⇧" }
        if flags.contains(.command) { cg |= CGEventFlags.maskCommand.rawValue; symbols += "⌘" }
        let key = event.charactersIgnoringModifiers?.uppercased() ?? "#\(event.keyCode)"
        return KeyShortcut(keyCode: event.keyCode, modifiers: cg, display: symbols + key)
    }
}
