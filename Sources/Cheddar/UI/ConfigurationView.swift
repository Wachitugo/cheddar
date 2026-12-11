import SwiftUI

/// Ventana de configuración por dispositivo. Hoy todas las capacidades se muestran
/// deshabilitadas ("Próximamente") hasta que su protocolo esté verificado.
struct ConfigurationView: View {
    let mouse: DetectedMouse
    @ObservedObject var settings: Settings
    /// Abre la herramienta "Medir DPI" con este mouse preseleccionado.
    var onMeasureDPI: () -> Void = {}
    @State private var config: MouseConfig?

    private var capabilities: Set<MouseCapability> { mouse.capabilities }

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider()
            TabView {
                tab("Rendimiento", symbol: "speedometer",
                    [.dpiStages, .pollingRate, .liftOffDistance, .motionSync, .angleSnapping, .rippleControl])
                tab("Botones", symbol: "computermouse", [.buttonRemap, .debounce, .profiles])
                tab("Iluminación", symbol: "lightbulb", [.rgb])
                tab("Energía", symbol: "bolt", [.sleepTimer])
            }
            .padding(16)
        }
        .frame(width: 520, height: 440)
        .task {
            guard let driver = mouse.driver as? any ConfigurableDriver else { return }
            let info = mouse.info
            config = await Task.detached { driver.readConfig(info) }.value
        }
    }

    private var header: some View {
        HStack(spacing: 12) {
            Image(systemName: "computermouse.fill").font(.system(size: 24)).foregroundStyle(.secondary)
            VStack(alignment: .leading, spacing: 2) {
                Text(mouse.name).font(.headline)
                Text("\(mouse.brand) · \(mouse.info.vidPid) · \(mouse.driver.displayName)")
                    .font(.caption).foregroundStyle(.secondary)
            }
            Spacer()
        }
        .padding(16)
    }

    private func tab(_ title: String, symbol: String, _ items: [MouseCapability]) -> some View {
        let supported = items.filter(capabilities.contains)
        return Form {
            if items.contains(.dpiStages) {
                Section("Herramientas") {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text("DPI medido")
                            Text("Mide el DPI real del sensor con una regla (solo lectura).")
                                .font(.caption).foregroundStyle(.secondary)
                        }
                        Spacer()
                        Text(settings.measuredDPI[mouse.info.vidPid].map { "\($0) DPI" } ?? "—")
                            .monospacedDigit().foregroundStyle(.secondary)
                        Button("Medir DPI…", action: onMeasureDPI)
                    }
                }
            }
            if supported.isEmpty {
                Section {
                    Label("Próximamente para este modelo", systemImage: "clock.badge.checkmark")
                        .font(.headline)
                    Text("La configuración se habilitará cuando el protocolo de este mouse esté capturado y probado en hardware. Escribir comandos sin verificar podría desconfigurarlo.")
                        .font(.callout).foregroundStyle(.secondary)
                    Link("¿Quieres ayudar? Lee cómo agregar soporte", destination: AppLinks.addingDriver)
                }
            }
            Section {
                ForEach(items) { capability in
                    HStack {
                        Text(capability.title)
                        Spacer()
                        Text(capabilities.contains(capability) ? value(for: capability) : "Próximamente")
                            .foregroundStyle(.secondary)
                    }
                    .disabled(!capabilities.contains(capability))
                    .opacity(capabilities.contains(capability) ? 1 : 0.5)
                }
            }
        }
        .formStyle(.grouped)
        .tabItem { Label(title, systemImage: symbol) }
    }

    private func value(for capability: MouseCapability) -> String {
        guard let config else { return "…" }
        switch capability {
        case .dpiStages: return config.dpiStages.map { $0.map(String.init).joined(separator: " / ") } ?? "—"
        case .pollingRate: return config.pollingRateHz.map { "\($0) Hz" } ?? "—"
        case .liftOffDistance: return config.liftOffDistanceMM.map { "\($0) mm" } ?? "—"
        case .debounce: return config.debounceMs.map { "\($0) ms" } ?? "—"
        case .sleepTimer: return config.sleepTimerSeconds.map { "\($0) s" } ?? "—"
        case .angleSnapping: return config.angleSnapping.map { $0 ? "Sí" : "No" } ?? "—"
        case .rippleControl: return config.rippleControl.map { $0 ? "Sí" : "No" } ?? "—"
        case .motionSync: return config.motionSync.map { $0 ? "Sí" : "No" } ?? "—"
        case .profiles: return config.activeProfile.map { "Perfil \($0 + 1)" } ?? "—"
        case .buttonRemap: return config.buttons.map { "\($0.count) botones" } ?? "—"
        case .rgb: return config.rgb?.effect.rawValue ?? "—"
        }
    }
}
