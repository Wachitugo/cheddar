import AppKit
import SwiftUI

/// Herramienta "Medir DPI": cuenta el movimiento crudo del sensor mientras el usuario
/// desplaza el mouse una distancia conocida junto a una regla. Solo mide; no cambia nada.
struct MeasureDPIView: View {
    @ObservedObject var settings: Settings
    @StateObject private var monitor = RawMouseMonitor()

    /// Mouse preseleccionado (p. ej. al abrir desde "Configurar…"); `nil` = todos.
    var preselectedVidPid: String?

    @State private var mice: [MouseTarget] = []
    @State private var selectedID = ""          // "" = todos los mouses
    @State private var unit: DistanceUnit = .centimeters
    @State private var distance: Double = 10
    @State private var phase: Phase = .setup
    @State private var results: [Double] = []
    @State private var access = InputMonitoringAccess.current
    @State private var openFailed = false

    enum Phase { case setup, measuring, result }

    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            header
            if access != .granted || openFailed { permissionBanner }
            Divider()
            switch phase {
            case .setup: setup
            case .measuring: measuring
            case .result: result
            }
            Spacer(minLength: 0)
            Label(L("Only measures; it doesn't change the DPI. Keep the mouse straight; mice with angle snapping or motion sync can vary by ±3 %."),
                  systemImage: "info.circle")
                .font(.caption).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(20)
        .frame(maxWidth: 520, minHeight: 470)
        .onAppear(perform: loadMice)
        .onDisappear { monitor.stop() }
    }

    // MARK: - Secciones

    private var header: some View {
        HStack(spacing: 12) {
            Image(systemName: "ruler").font(.system(size: 26)).foregroundStyle(.tint)
            VStack(alignment: .leading, spacing: 2) {
                Text(L("Measure DPI")).font(.title2.bold())
                Text(L("Move the mouse a known distance and Cheddar calculates its real DPI."))
                    .font(.callout).foregroundStyle(.secondary)
            }
        }
    }

    private var permissionBanner: some View {
        InputMonitoringBanner(access: Binding(get: { access }, set: { access = $0; openFailed = false }))
    }

    private var setup: some View {
        Form {
            Picker(L("Mouse"), selection: $selectedID) {
                Text(L("All mice")).tag("")
                ForEach(mice) { mouse in Text("\(mouse.name) (\(mouse.vidPid))").tag(mouse.id) }
            }
            Picker(L("Unit"), selection: Binding(get: { unit }, set: { unit = $0; distance = $0.defaultDistance })) {
                Text(L("Centimeters")).tag(DistanceUnit.centimeters)
                Text(L("Inches")).tag(DistanceUnit.inches)
            }
            .pickerStyle(.segmented)
            Picker(L("Distance"), selection: $distance) {
                ForEach(unit.presets, id: \.self) { value in Text("\(Int(value)) \(unit.symbol)").tag(value) }
            }
            .pickerStyle(.segmented)
            Text(LocalizedStringKey(L("1. Place a ruler next to the mouse and line up the edge of the mouse with 0.\n2. Press **Start** and slide the mouse in a straight line to %@.\n3. Press **Finish** (or Return / Space).", "\(Int(distance)) \(unit.symbol)")))
                .font(.callout).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            HStack {
                Spacer()
                Button(L("Start"), action: begin).keyboardShortcut(.defaultAction)
            }
        }
        .formStyle(.grouped)
        .scrollDisabled(true)
    }

    private var measuring: some View {
        VStack(spacing: 14) {
            Text(L("Slide the mouse %@ in a straight line…", "\(Int(distance)) \(unit.symbol)"))
                .font(.headline)
            HStack(spacing: 28) {
                counter("X", monitor.sumX)
                counter("Y", monitor.sumY)
            }
            if let live = DPIMath.dpi(counts: DPIMath.dominantCounts(x: monitor.sumX, y: monitor.sumY),
                                      distance: distance, unit: unit) {
                Text("≈ \(DPIMath.rounded(live)) DPI").font(.title3.monospacedDigit()).foregroundStyle(.secondary)
            }
            HStack {
                Button(L("Cancel")) { monitor.stop(); phase = .setup }
                    .keyboardShortcut(.cancelAction)
                Button(L("Finish"), action: finish).keyboardShortcut(.defaultAction)
                // Espacio también termina (botón invisible con su propio atajo).
                Button("", action: finish).keyboardShortcut(.space, modifiers: []).hidden().frame(width: 0)
            }
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 8)
    }

    private var result: some View {
        VStack(alignment: .leading, spacing: 12) {
            if let last = results.last {
                HStack(alignment: .firstTextBaseline) {
                    Text("\(DPIMath.rounded(last))").font(.system(size: 44, weight: .bold).monospacedDigit())
                    Text("DPI").font(.title2).foregroundStyle(.secondary)
                    Spacer()
                    Text(L("exact: %@", String(format: "%.0f", last))).font(.callout.monospacedDigit()).foregroundStyle(.secondary)
                }
            } else {
                Label(L("No movement was recorded. Did you choose the right mouse?"), systemImage: "exclamationmark.triangle")
            }
            if results.count > 1, let avg = DPIMath.average(results) {
                Text(LocalizedStringKey(L("Average of %@ measurements: **%@ DPI** (%@)", "\(results.count)", "\(DPIMath.rounded(avg))", String(format: "%.0f", avg))))
                if let spread = DPIMath.spread(results), spread > 0.05 {
                    Label(L("Measurements differ by more than 5 %: repeat more carefully."), systemImage: "exclamationmark.triangle")
                        .font(.callout).foregroundStyle(.orange)
                }
            }
            if results.count < 3 {
                Text(L("Tip: take 3 measurements and use the average.")).font(.callout).foregroundStyle(.secondary)
            }
            HStack {
                Button(L("Clear measurements")) { results.removeAll(); phase = .setup }
                Spacer()
                Button(L("Repeat"), action: begin).keyboardShortcut(.defaultAction)
            }
        }
    }

    private func counter(_ axis: String, _ value: Int) -> some View {
        VStack(spacing: 2) {
            Text(axis).font(.caption).foregroundStyle(.secondary)
            Text("\(value)").font(.system(size: 30, weight: .semibold).monospacedDigit())
        }
        .frame(minWidth: 120)
    }

    // MARK: - Acciones

    private func loadMice() {
        mice = RawMouseMonitor.availableMice()
        if let preselectedVidPid, let match = mice.first(where: { $0.vidPid == preselectedVidPid }) {
            selectedID = match.id
        }
        access = InputMonitoringAccess.current
    }

    private func begin() {
        if access != .granted {
            InputMonitoringAccess.request()
            access = InputMonitoringAccess.current
        }
        let targets = mice.filter { $0.id == selectedID }
        openFailed = !monitor.start(targets: targets)
        if !openFailed { phase = .measuring }
    }

    private func finish() {
        guard phase == .measuring else { return }
        monitor.stop()
        let counts = DPIMath.dominantCounts(x: monitor.sumX, y: monitor.sumY)
        if let dpi = DPIMath.dpi(counts: counts, distance: distance, unit: unit) {
            results.append(dpi)
            if let target = mice.first(where: { $0.id == selectedID }), let avg = DPIMath.average(results) {
                settings.measuredDPI[target.vidPid] = DPIMath.rounded(avg)
            }
        }
        phase = .result
    }
}
