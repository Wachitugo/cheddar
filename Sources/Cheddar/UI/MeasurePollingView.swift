import SwiftUI

/// Herramienta "Medir polling rate": cuenta los reports por segundo del mouse mientras el
/// usuario lo mueve en círculos durante unos segundos. Solo mide; no cambia nada.
struct MeasurePollingView: View {
    @ObservedObject var settings: Settings
    @StateObject private var monitor = RawMouseMonitor()
    var preselectedVidPid: String?

    @State private var mice: [MouseTarget] = []
    @State private var selectedID = ""
    @State private var access = InputMonitoringAccess.current
    @State private var openFailed = false
    @State private var remaining = 0
    @State private var result: PollingMath.Result?
    @State private var finished = false
    @State private var timer: Timer?

    static let duration = 3

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            HStack(spacing: 12) {
                Image(systemName: "waveform.path.ecg").font(.system(size: 26)).foregroundStyle(.tint)
                VStack(alignment: .leading, spacing: 2) {
                    Text("Medir polling rate").font(.title2.bold())
                    Text("Cuántas veces por segundo el mouse le informa su posición al Mac.")
                        .font(.callout).foregroundStyle(.secondary)
                }
            }
            if access != .granted || openFailed {
                InputMonitoringBanner(access: Binding(get: { access }, set: { access = $0; openFailed = false }))
            }
            Divider()
            Picker("Mouse", selection: $selectedID) {
                Text("Todos los mouses").tag("")
                ForEach(mice) { mouse in Text("\(mouse.name) (\(mouse.vidPid))").tag(mouse.id) }
            }
            .disabled(remaining > 0)

            if remaining > 0 {
                VStack(spacing: 6) {
                    Text("Mueve el mouse en círculos rápidos…").font(.headline)
                    Text("\(remaining)").font(.system(size: 44, weight: .bold).monospacedDigit())
                }
                .frame(maxWidth: .infinity)
            } else if let result {
                VStack(alignment: .leading, spacing: 6) {
                    HStack(alignment: .firstTextBaseline) {
                        Text("≈ \(result.nearest)").font(.system(size: 44, weight: .bold).monospacedDigit())
                        Text("Hz").font(.title2).foregroundStyle(.secondary)
                    }
                    Text(String(format: "Promedio: %.0f Hz · Máximo: %.0f Hz · %d reports", result.average, result.peak, result.samples))
                        .font(.callout.monospacedDigit()).foregroundStyle(.secondary)
                }
            } else if finished {
                Label("Muy pocos reports: mueve el mouse sin parar durante la medición.", systemImage: "exclamationmark.triangle")
            } else {
                Text("Pulsa **Medir** y mueve el mouse en círculos sin parar durante \(Self.duration) segundos.")
                    .font(.callout).foregroundStyle(.secondary)
            }

            Spacer(minLength: 0)
            Label("El valor depende del movimiento: en reposo o con movimientos lentos el mouse envía menos reports. Algunos puertos USB, hubs o receptores limitan la frecuencia; macOS puede agrupar reports por encima de 1000 Hz.",
                  systemImage: "info.circle")
                .font(.caption).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            HStack {
                Spacer()
                Button(result == nil && !finished ? "Medir" : "Medir de nuevo", action: begin)
                    .keyboardShortcut(.defaultAction)
                    .disabled(remaining > 0)
            }
        }
        .padding(20)
        .frame(width: 460, height: 420)
        .onAppear {
            mice = RawMouseMonitor.availableMice()
            if let preselectedVidPid, let match = mice.first(where: { $0.vidPid == preselectedVidPid }) { selectedID = match.id }
        }
        .onDisappear { timer?.invalidate(); monitor.stop() }
    }

    private func begin() {
        if access != .granted { InputMonitoringAccess.request(); access = InputMonitoringAccess.current }
        result = nil
        finished = false
        openFailed = !monitor.start(targets: mice.filter { $0.id == selectedID })
        guard !openFailed else { return }
        remaining = Self.duration
        timer = Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { t in
            remaining -= 1
            guard remaining <= 0 else { return }
            t.invalidate()
            monitor.stop()
            result = PollingMath.analyze(monitor.reportTimes)
            finished = true
            if let result, let target = mice.first(where: { $0.id == selectedID }) {
                settings.measuredPollingHz[target.vidPid] = result.nearest
            }
        }
    }
}
