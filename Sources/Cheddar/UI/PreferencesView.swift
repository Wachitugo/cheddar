import ServiceManagement
import SwiftUI

struct PreferencesView: View {
    @ObservedObject var settings: Settings
    @ObservedObject var manager: DeviceManager
    @ObservedObject var tap: EventTapController
    var actions: SoftwareSettingsActions
    @ObservedObject var updates: UpdateChecker
    var onCheckUpdates: () -> Void
    var onRequestNotifications: () -> Void

    @State private var launchAtLogin = SMAppService.mainApp.status == .enabled
    @State private var loginError: String?

    private var version: String {
        Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "dev"
    }

    var body: some View {
        TabView {
            general.tabItem { Label("General", systemImage: "gearshape") }
            SoftwareSettingsView(settings: settings, tap: tap, actions: actions)
                .tabItem { Label("Mouse", systemImage: "computermouse") }
        }
        .padding(.top, 8)
        .frame(width: 500, height: 620)
    }

    private var general: some View {
        Form {
            Section {
                if manager.mice.isEmpty {
                    Text("No se detectó ningún mouse compatible.").foregroundStyle(.secondary)
                }
                ForEach(manager.mice) { mouse in
                    DeviceRow(mouse: mouse, state: manager.states[mouse.id])
                }
                Picker("Mostrar en la barra", selection: $settings.primaryMouseID) {
                    Text("Automático (menor batería)").tag("")
                    ForEach(manager.mice) { Text($0.name).tag($0.id) }
                }
                Toggle("Usar drivers experimentales", isOn: $settings.enableExperimental)
            } header: {
                Text("Dispositivos")
            } footer: {
                Text("Los drivers experimentales se basan en documentación de otros proyectos y no se han probado en hardware. Solo consultan la batería, nunca cambian la configuración del mouse.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            Section("General") {
                Toggle("Abrir al iniciar sesión", isOn: Binding(
                    get: { launchAtLogin },
                    set: { launchAtLogin = $0; setLaunchAtLogin($0) }))
                if let loginError {
                    Text(loginError).font(.caption).foregroundStyle(.red)
                }
                Picker("Actualizar cada", selection: $settings.refreshInterval) {
                    ForEach(Settings.refreshOptions, id: \.seconds) { Text($0.title).tag($0.seconds) }
                }
            }

            Section("Barra de menú") {
                Picker("Estilo del ícono", selection: $settings.iconStyle) {
                    ForEach(IconStyle.allCases) { Text($0.title).tag($0) }
                }
                Toggle("Mostrar porcentaje", isOn: $settings.showPercentage)
                    .disabled(settings.iconStyle == .textOnly)
            }

            Section {
                VStack(alignment: .leading) {
                    HStack {
                        Text("Umbral de batería baja")
                        Spacer()
                        Text("\(settings.lowThreshold)%").monospacedDigit().foregroundStyle(.secondary)
                    }
                    Slider(value: Binding(get: { Double(settings.lowThreshold) },
                                          set: { settings.lowThreshold = Int($0) }),
                           in: 5...50, step: 5)
                }
                Toggle("Notificar cuando esté baja", isOn: Binding(
                    get: { settings.notifyLowBattery },
                    set: { settings.notifyLowBattery = $0; if $0 { onRequestNotifications() } }))
            } header: {
                Text("Batería baja")
            } footer: {
                Text("Rojo por debajo del umbral y naranja por debajo del doble.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            Section {
                Toggle("Buscar actualizaciones automáticamente", isOn: $settings.checkForUpdates)
                LabeledContent("Última comprobación", value: lastCheckText)
                HStack {
                    Button("Buscar ahora", action: onCheckUpdates)
                        .disabled(updates.status == .checking)
                    if updates.status == .checking { ProgressView().controlSize(.small) }
                    Spacer()
                    Text(updateStatusText).font(.caption).foregroundStyle(updateStatusColor)
                }
            } header: {
                Text("Actualizaciones")
            } footer: {
                Text("Cheddar solo se conecta a api.github.com para ver si hay una versión nueva, una vez al día. No envía datos tuyos ni de tu mouse.")
                    .font(.caption).foregroundStyle(.secondary)
            }

            Section("Acerca de Cheddar") {
                LabeledContent("Versión", value: version)
                Link("Ver el proyecto en GitHub", destination: AppLinks.repository)
                Link("¿Tu mouse no aparece? Repórtalo", destination: AppLinks.newDevice)
            }
        }
        .formStyle(.grouped)
    }

    private var lastCheckText: String {
        guard let date = updates.lastCheck else { return "Nunca" }
        return date.formatted(date: .abbreviated, time: .shortened)
    }

    private var updateStatusText: String {
        switch updates.status {
        case .idle: return updates.available.map { "Disponible: v\($0.version?.description ?? $0.tagName)" } ?? ""
        case .checking: return "Buscando…"
        case .upToDate: return "Estás al día (v\(version))"
        case .available(let release): return "Disponible: v\(release.version?.description ?? release.tagName)"
        case .failed(let message): return message
        }
    }

    private var updateStatusColor: Color {
        switch updates.status {
        case .failed: return .orange
        case .available: return .accentColor
        default: return updates.available == nil ? .secondary : .accentColor
        }
    }

    private func setLaunchAtLogin(_ enabled: Bool) {
        do {
            if enabled { try SMAppService.mainApp.register() } else { try SMAppService.mainApp.unregister() }
            loginError = nil
        } catch {
            loginError = "No se pudo cambiar: \(error.localizedDescription)"
            launchAtLogin = SMAppService.mainApp.status == .enabled
        }
    }
}

private struct DeviceRow: View {
    let mouse: DetectedMouse
    let state: MouseState?

    var body: some View {
        HStack(spacing: 10) {
            Image(systemName: "computermouse.fill").foregroundStyle(.secondary)
            VStack(alignment: .leading, spacing: 2) {
                Text(mouse.name).font(.system(size: 13, weight: .medium))
                Text("\(mouse.brand) · \(mouse.info.vidPid) · \(mouse.driver.displayName)")
                    .font(.caption).foregroundStyle(.secondary)
            }
            Spacer()
            Text(state?.percent.map { "\($0)%" } ?? "--").monospacedDigit().foregroundStyle(.secondary)
            Text(mouse.driver.status.title)
                .font(.system(size: 10, weight: .semibold))
                .padding(.horizontal, 6).padding(.vertical, 2)
                .background(Capsule().fill(mouse.driver.status == .verified ? Color.green.opacity(0.2) : Color.purple.opacity(0.2)))
                .foregroundStyle(mouse.driver.status == .verified ? .green : .purple)
        }
    }
}

enum AppLinks {
    static let repository = URL(string: "https://github.com/Wachitugo/cheddar")!
    static let addingDriver = URL(string: "https://github.com/Wachitugo/cheddar/blob/main/docs/ADDING_A_DRIVER.md")!
    static let newDevice = URL(string: "https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml")!
    static let captureProtocol = URL(string: "https://github.com/Wachitugo/cheddar/blob/main/CONTRIBUTING.md#capturar-protocolo")!
}
