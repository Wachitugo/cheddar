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
            Label("Solo mide, no cambia el DPI. Mantén el mouse recto; los mouses con «angle snapping» o «motion sync» pueden variar ±3 %.",
                  systemImage: "info.circle")
                .font(.caption).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
        }
        .padding(20)
        .frame(width: 460, height: 470)
        .onAppear(perform: loadMice)
        .onDisappear { monitor.stop() }
    }

    // MARK: - Secciones

    private var header: some View {
        HStack(spacing: 12) {
            Image(systemName: "ruler").font(.system(size: 26)).foregroundStyle(.tint)
            VStack(alignment: .leading, spacing: 2) {
                Text("Medir DPI").font(.title2.bold())
                Text("Mueve el mouse una distancia conocida y Cheddar calcula su DPI real.")
                    .font(.callout).foregroundStyle(.secondary)
            }
        }
    }

    private var permissionBanner: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label("Se necesita el permiso «Monitoreo de entrada»", systemImage: "lock.shield")
                .font(.headline)
            Text("Para leer el movimiento crudo del sensor, macOS pide este permiso. Cheddar solo lo usa mientras mides y no registra teclas ni guarda nada.")
                .font(.callout).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            HStack {
                Button("Permitir") {
                    InputMonitoringAccess.request()
                    access = InputMonitoringAccess.current
                }
                Button("Abrir Ajustes del Sistema") { NSWorkspace.shared.open(InputMonitoringAccess.settingsURL) }
                Button("Volver a comprobar") { access = InputMonitoringAccess.current; openFailed = false }
            }
            .controlSize(.small)
        }
        .padding(12)
        .background(.orange.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
    }

    private var setup: some View {
        Form {
            Picker("Mouse", selection: $selectedID) {
                Text("Todos los mouses").tag("")
                ForEach(mice) { mouse in Text("\(mouse.name) (\(mouse.vidPid))").tag(mouse.id) }
            }
            Picker("Unidad", selection: Binding(get: { unit }, set: { unit = $0; distance = $0.defaultDistance })) {
                Text("Centímetros").tag(DistanceUnit.centimeters)
                Text("Pulgadas").tag(DistanceUnit.inches)
            }
            .pickerStyle(.segmented)
            Picker("Distancia", selection: $distance) {
                ForEach(unit.presets, id: \.self) { value in Text("\(Int(value)) \(unit.symbol)").tag(value) }
            }
            .pickerStyle(.segmented)
            Text("1. Pon una regla junto al mouse y alinea el borde del mouse con el 0.\n2. Pulsa **Empezar** y desliza el mouse en línea recta hasta \(Int(distance)) \(unit.symbol).\n3. Pulsa **Terminar** (o Enter / Espacio).")
                .font(.callout).foregroundStyle(.secondary)
                .fixedSize(horizontal: false, vertical: true)
            HStack {
                Spacer()
                Button("Empezar", action: begin).keyboardShortcut(.defaultAction)
            }
        }
        .formStyle(.grouped)
        .scrollDisabled(true)
    }

    private var measuring: some View {
        VStack(spacing: 14) {
            Text("Desliza el mouse \(Int(distance)) \(unit.symbol) en línea recta…")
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
                Button("Cancelar") { monitor.stop(); phase = .setup }
                    .keyboardShortcut(.cancelAction)
                Button("Terminar", action: finish).keyboardShortcut(.defaultAction)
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
                    Text(String(format: "exacto: %.0f", last)).font(.callout.monospacedDigit()).foregroundStyle(.secondary)
                }
            } else {
                Label("No se registró movimiento. ¿Elegiste el mouse correcto?", systemImage: "exclamationmark.triangle")
            }
            if results.count > 1, let avg = DPIMath.average(results) {
                Text("Promedio de \(results.count) mediciones: **\(DPIMath.rounded(avg)) DPI** (\(String(format: "%.0f", avg)))")
                if let spread = DPIMath.spread(results), spread > 0.05 {
                    Label("Las mediciones difieren más de 5 %: repite con más cuidado.", systemImage: "exclamationmark.triangle")
                        .font(.callout).foregroundStyle(.orange)
                }
            }
            if results.count < 3 {
                Text("Consejo: haz 3 mediciones y usa el promedio.").font(.callout).foregroundStyle(.secondary)
            }
            HStack {
                Button("Borrar mediciones") { results.removeAll(); phase = .setup }
                Spacer()
                Button("Repetir", action: begin).keyboardShortcut(.defaultAction)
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
