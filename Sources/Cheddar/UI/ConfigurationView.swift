import SwiftUI

/// Ventana de configuración por dispositivo.
///
/// - **Ajustes de Cheddar**: por software, funcionan con cualquier mouse.
/// - **Hardware** (Rendimiento, Botones, Iluminación, Energía): se guardan en el propio mouse y
///   requieren el protocolo del fabricante; se muestran deshabilitados hasta verificarlo.
struct ConfigurationView: View {
    let mouse: DetectedMouse
    @ObservedObject var settings: Settings
    @ObservedObject var tap: EventTapController
    var actions: SoftwareSettingsActions
    @State private var config: MouseConfig?

    private var capabilities: Set<MouseCapability> { mouse.capabilities }
    private var vidPid: String { mouse.info.vidPid }

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider()
            TabView {
                SoftwareSettingsView(settings: settings, tap: tap, actions: actions, vidPid: vidPid)
                    .tabItem { Label("Ajustes de Cheddar", systemImage: "slider.horizontal.3") }
                tab("Rendimiento", symbol: "speedometer",
                    [.dpiStages, .pollingRate, .liftOffDistance, .motionSync, .angleSnapping, .rippleControl])
                tab("Botones", symbol: "computermouse", [.buttonRemap, .debounce, .profiles])
                tab("Iluminación", symbol: "lightbulb", [.rgb])
                tab("Energía", symbol: "bolt", [.sleepTimer])
            }
            .padding(16)
        }
        .frame(width: 580, height: 620)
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
                Text("\(mouse.brand) · \(vidPid) · \(mouse.driver.displayName)")
                    .font(.caption).foregroundStyle(.secondary)
            }
            Spacer()
        }
        .padding(16)
    }

    private func tab(_ title: String, symbol: String, _ items: [MouseCapability]) -> some View {
        Form {
            Section {
                ForEach(items) { capability in
                    if capabilities.contains(capability) {
                        HStack {
                            Text(capability.title)
                            Spacer()
                            Text(value(for: capability)).foregroundStyle(.secondary)
                        }
                    } else {
                        HardwareRow(capability: capability,
                                    documented: mouse.driver.documentedCapabilities.contains(capability),
                                    measured: measured(capability),
                                    measure: measureAction(capability))
                    }
                }
            } header: {
                Text("Ajustes del mouse (hardware)")
            } footer: {
                Text("Estos ajustes se guardan en la memoria del mouse y necesitan el protocolo del fabricante. Cheddar no envía comandos de escritura sin verificarlos en hardware real, para no desconfigurar tu mouse. Mientras tanto, revisa la pestaña «Ajustes de Cheddar».")
                    .font(.caption).foregroundStyle(.secondary)
            }
        }
        .formStyle(.grouped)
        .tabItem { Label(title, systemImage: symbol) }
    }

    private func measured(_ capability: MouseCapability) -> String? {
        switch capability {
        case .dpiStages: return settings.measuredDPI[vidPid].map { "DPI medido: \($0)" }
        case .pollingRate: return settings.measuredPollingHz[vidPid].map { "Polling medido: \($0) Hz" }
        default: return nil
        }
    }

    private func measureAction(_ capability: MouseCapability) -> (() -> Void)? {
        switch capability {
        case .dpiStages: return { actions.measureDPI(vidPid) }
        case .pollingRate: return { actions.measurePolling(vidPid) }
        default: return nil
        }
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

/// Fila de un ajuste de hardware no disponible: explica por qué y cómo ayudar.
private struct HardwareRow: View {
    let capability: MouseCapability
    let documented: Bool
    let measured: String?
    let measure: (() -> Void)?

    var body: some View {
        HStack(alignment: .top, spacing: 10) {
            VStack(alignment: .leading, spacing: 3) {
                Text(capability.title)
                Text("Requiere el protocolo del fabricante · "
                     + (documented ? "Protocolo documentado, sin verificar" : "Sin protocolo para este modelo"))
                    .font(.caption).foregroundStyle(.secondary)
                Link("Ayuda a habilitarlo", destination: AppLinks.captureProtocol).font(.caption)
            }
            Spacer()
            if let measure {
                VStack(alignment: .trailing, spacing: 4) {
                    if let measured { Text(measured).font(.callout.monospacedDigit()).foregroundStyle(.secondary) }
                    Button("Medir", action: measure).controlSize(.small)
                }
            } else {
                Image(systemName: documented ? "doc.text.magnifyingglass" : "lock")
                    .foregroundStyle(.tertiary)
            }
        }
    }
}
