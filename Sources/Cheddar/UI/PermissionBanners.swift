import AppKit
import SwiftUI

/// Aviso del permiso "Monitoreo de entrada" (herramientas de medición).
struct InputMonitoringBanner: View {
    @Binding var access: InputMonitoringAccess

    var body: some View {
        PermissionBanner(
            title: "Se necesita el permiso «Monitoreo de entrada»",
            message: "Para leer el movimiento crudo del sensor, macOS pide este permiso. Cheddar solo lo usa mientras mides y no registra teclas ni guarda nada.",
            request: { InputMonitoringAccess.request(); access = InputMonitoringAccess.current },
            settingsURL: InputMonitoringAccess.settingsURL,
            recheck: { access = InputMonitoringAccess.current })
    }
}

/// Aviso del permiso "Accesibilidad" (botones y scroll por software).
struct AccessibilityBanner: View {
    var onRecheck: () -> Void

    var body: some View {
        PermissionBanner(
            title: "Se necesita el permiso «Accesibilidad»",
            message: "Para cambiar lo que hacen los botones y la rueda, macOS exige este permiso. Cheddar solo intercepta clics de botones extra y el scroll de la rueda; no lee el teclado.",
            request: { EventTapController.requestTrust(); onRecheck() },
            settingsURL: EventTapController.accessibilitySettingsURL,
            recheck: onRecheck)
    }
}

private struct PermissionBanner: View {
    let title: String
    let message: String
    let request: () -> Void
    let settingsURL: URL
    let recheck: () -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(title, systemImage: "lock.shield").font(.headline)
            Text(message).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            HStack {
                Button("Permitir", action: request)
                Button("Abrir Ajustes del Sistema") { NSWorkspace.shared.open(settingsURL) }
                Button("Volver a comprobar", action: recheck)
            }
            .controlSize(.small)
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(.orange.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
    }
}
