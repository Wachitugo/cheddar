import SwiftUI

/// Datos que muestra una tarjeta (valor plano: facilita previews y pruebas).
struct MouseCardModel {
    var name: String
    var brand: String
    var experimental: Bool
    var state: MouseState
    var kind: DeviceKind = .mouse
    /// Dispositivo reconocido sin lectura de batería: enlace al issue donde ayudar.
    var helpURL: URL? = nil
    /// Umbral de batería baja de este dispositivo (`nil` = el general).
    var threshold: Int? = nil
}

/// Tarjeta de un mouse en el menú: nombre, marca, porcentaje, barra y estado.
struct MenuCardView: View {
    let model: MouseCardModel
    @ObservedObject var settings: Settings
    var now: Date = Date()
    /// Si no es nil se muestra el botón "Configurar…".
    var onConfigure: (() -> Void)?

    var body: some View {
        HStack(spacing: 12) {
            ZStack {
                RoundedRectangle(cornerRadius: 9, style: .continuous).fill(.quaternary)
                Image(systemName: model.kind.symbol).font(.system(size: model.kind == .keyboard ? 16 : 19)).foregroundStyle(tint)
                if model.state.charging == true {
                    Image(systemName: "bolt.fill").font(.system(size: 9, weight: .bold))
                        .foregroundStyle(.yellow).offset(x: 12, y: 12)
                }
            }
            .frame(width: 40, height: 40)

            VStack(alignment: .leading, spacing: 5) {
                HStack(alignment: .firstTextBaseline, spacing: 6) {
                    Text(model.name).font(.system(size: 13, weight: .semibold)).lineLimit(1)
                    if model.experimental {
                        Text(L("Experimental"))
                            .font(.system(size: 9, weight: .semibold))
                            .padding(.horizontal, 5).padding(.vertical, 1.5)
                            .background(Capsule().fill(Color.purple.opacity(0.22)))
                            .foregroundStyle(.purple)
                    }
                    Spacer(minLength: 4)
                    Text(model.state.percent.map { "\($0)%" } ?? "--")
                        .font(.system(size: 13, weight: .semibold).monospacedDigit())
                }
                GeometryReader { geo in
                    ZStack(alignment: .leading) {
                        Capsule().fill(.quaternary)
                        Capsule().fill(tint).frame(width: geo.size.width * CGFloat(model.state.percent ?? 0) / 100)
                    }
                }
                .frame(height: 5)
                HStack {
                    Text(statusText).font(.system(size: 11)).foregroundStyle(.secondary)
                        .lineLimit(1).minimumScaleFactor(0.85).truncationMode(.tail)
                        .help(statusText)
                    Spacer(minLength: 4)
                    if let onConfigure {
                        Text(L("Configure…"))
                            .font(.system(size: 11, weight: .medium))
                            .fixedSize()
                            .layoutPriority(1)
                            .foregroundStyle(Color.accentColor)
                            .contentShape(Rectangle())
                            .onTapGesture(perform: onConfigure)
                            .accessibilityAddTraits(.isButton)
                    }
                }
            }
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 9)
        .frame(width: 330)
    }

    private var tint: Color { model.tint(settings) }
    private var statusText: String { model.statusText(now: now) }
}

extension MouseCardModel {
    /// Green / orange / red by battery level (green while charging, grey without a reading).
    func tint(_ settings: Settings) -> Color {
        if state.charging == true { return .green }
        guard let p = state.percent else { return .secondary }
        switch settings.level(for: p, threshold: threshold) {
        case .critical: return .red
        case .low: return .orange
        case .normal: return .green
        }
    }

    /// "AJAZZ · 2 min ago", "AJAZZ · charging", "Asleep · last reading …".
    func statusText(now: Date) -> String {
        if helpURL != nil, state.percent == nil { return L("Battery not supported yet") }
        // Cargando sin nivel (p. ej. AJ159 Pro en el cable): no hay lectura que esperar.
        if state.percent == nil, state.charging == true, !state.stale { return L("%@ · charging", brand) }
        guard state.percent != nil, let updated = state.updated else {
            return L("%@ · waiting for a reading…", brand)
        }
        let when: String
        if now.timeIntervalSince(updated) < 60 {
            when = L("just now")
        } else {
            let f = RelativeDateTimeFormatter()
            f.locale = AppLanguage.locale
            f.unitsStyle = .short
            when = f.localizedString(for: updated, relativeTo: now)
        }
        if state.stale { return L("Asleep · last reading %@", when) }
        return state.charging == true ? L("%@ · charging", brand) : "\(brand) · \(when)"
    }
}

/// Tarjeta enlazada a un mouse del `DeviceManager` (se actualiza sola mientras el menú está abierto).
struct LiveMouseCard: View {
    @ObservedObject var manager: DeviceManager
    @ObservedObject var settings: Settings
    let mouseID: String
    var onConfigure: (DetectedMouse) -> Void = { _ in }

    var body: some View {
        if let mouse = manager.mice.first(where: { $0.id == mouseID }) {
            let state = manager.states[mouse.id]
            MenuCardView(model: MouseCardModel(name: mouse.displayName(state), brand: mouse.brand,
                                               experimental: mouse.status(state) == .experimental,
                                               state: state ?? MouseState(), kind: mouse.kind, helpURL: mouse.helpURL,
                                               threshold: settings.lowThresholdOverrides[mouse.id]),
                         settings: settings,
                         onConfigure: { onConfigure(mouse) })
        }
    }
}

/// Estado vacío cuando no se detecta ningún dispositivo compatible.
struct EmptyStateView: View {
    var body: some View {
        HStack(spacing: 12) {
            ZStack {
                RoundedRectangle(cornerRadius: 9, style: .continuous).fill(.quaternary)
                Image(systemName: "computermouse").font(.system(size: 19)).foregroundStyle(.secondary)
            }
            .frame(width: 40, height: 40)
            VStack(alignment: .leading, spacing: 3) {
                Text(L("No supported devices")).font(.system(size: 13, weight: .semibold))
                Text(L("Connect the receiver or turn on the mouse or keyboard."))
                    .font(.system(size: 11)).foregroundStyle(.secondary)
            }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 14)
        .padding(.vertical, 9)
        .frame(width: 330)
    }
}
