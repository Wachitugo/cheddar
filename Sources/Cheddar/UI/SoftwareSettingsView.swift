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
                Text("Funcionan con cualquier mouse porque se aplican en macOS, sin el software del fabricante. Se aplican mientras Cheddar está abierto.")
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
                Button("Restablecer valores del sistema", role: .destructive) { confirmReset = true }
                    .confirmationDialog("¿Restablecer los ajustes por software?", isPresented: $confirmReset) {
                        Button("Restablecer", role: .destructive, action: actions.reset)
                    } message: {
                        Text("Se devuelve la aceleración del puntero a su valor anterior y se desactivan los cambios de botones y scroll.")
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
                Text(vidPid.flatMap { settings.measuredDPI[$0] }.map { "\($0) DPI medido" } ?? "—")
                    .monospacedDigit().foregroundStyle(.secondary)
                Button("Medir…") { actions.measureDPI(vidPid) }
            }
            HStack {
                Label("Polling rate", systemImage: "waveform.path.ecg")
                Spacer()
                Text(vidPid.flatMap { settings.measuredPollingHz[$0] }.map { "\($0) Hz medido" } ?? "—")
                    .monospacedDigit().foregroundStyle(.secondary)
                Button("Medir…") { actions.measurePolling(vidPid) }
            }
        } header: {
            Text("Mediciones")
        } footer: {
            Text("Solo miden; no cambian el mouse. Piden el permiso «Monitoreo de entrada» al usarlas.")
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var pointer: some View {
        Section {
            Toggle("Desactivar aceleración (movimiento 1:1, ideal para juegos)", isOn: Binding(
                get: { settings.pointerOverride && settings.disableAcceleration },
                set: { settings.pointerOverride = true; settings.disableAcceleration = $0 }))
            LabeledSlider(title: "Aceleración", value: Binding(
                get: { settings.pointerAcceleration },
                set: { settings.pointerOverride = true; settings.pointerAcceleration = $0 }),
                range: 0...3, step: 0.125, format: "%.2f")
                .disabled(settings.disableAcceleration)
            LabeledSlider(title: "Sensibilidad", value: Binding(
                get: { settings.pointerSensitivity },
                set: { settings.pointerOverride = true; settings.pointerSensitivity = $0 }),
                range: 0.25...4, step: 0.05, format: "×%.2f")
        } header: {
            Text("Puntero")
        } footer: {
            Text("Se aplica a todos los mouses (no al trackpad). Con la aceleración desactivada, el puntero avanza siempre lo mismo por cada cuenta del sensor. La sensibilidad cambia la resolución que macOS asume para el mouse; en algunos modelos puede no tener efecto: en ese caso cambia el DPI del mouse.")
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var buttons: some View {
        Section {
            Toggle("Personalizar botones", isOn: Binding(
                get: { settings.buttonRemapEnabled },
                set: { settings.buttonRemapEnabled = $0; if $0 && !EventTapController.isTrusted { EventTapController.requestTrust() } }))
            ForEach(ExtraButton.allCases) { button in
                ButtonBindingRow(button: button, binding: Binding(
                    get: { settings.buttonBindings[button.rawValue] ?? button.defaultBinding },
                    set: { settings.buttonBindings[button.rawValue] = $0 }))
            }
            .disabled(!settings.buttonRemapEnabled)
        } header: {
            Text("Botones")
        } footer: {
            Text("Se aplica a todos los mouses: macOS no indica de forma fiable qué mouse envió cada clic. Los clics izquierdo y derecho no se tocan. Requiere el permiso «Accesibilidad».")
                .font(.caption).foregroundStyle(.secondary)
        }
    }

    private var scroll: some View {
        Section {
            Toggle("Invertir dirección solo en el mouse", isOn: binding(\.scrollInvertMouse))
            LabeledSlider(title: "Velocidad de scroll", value: binding(\.scrollSpeed), range: 0.5...5, step: 0.25, format: "×%.2f")
                .disabled(settings.scrollLinear)
            Toggle("Scroll lineal (sin suavizado ni aceleración)", isOn: binding(\.scrollLinear))
            Stepper("Líneas por clic de la rueda: \(settings.scrollLines)", value: binding(\.scrollLines), in: 1...12)
                .disabled(!settings.scrollLinear)
        } header: {
            Text("Scroll")
        } footer: {
            Text("Solo afecta a la rueda del mouse: el trackpad y el Magic Mouse mantienen su comportamiento. Requiere el permiso «Accesibilidad».")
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
                    Text("Atajo").foregroundStyle(.secondary)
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
        Button(recording ? "Pulsa el atajo…" : (shortcut?.display ?? "Grabar atajo")) {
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
