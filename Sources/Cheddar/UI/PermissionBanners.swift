import AppKit
import Combine
import SwiftUI

/// Aviso del permiso "Monitoreo de entrada" (herramientas de medición).
struct InputMonitoringBanner: View {
    @Binding var access: InputMonitoringAccess

    var body: some View {
        PermissionBanner(
            title: String(localized: "perm.input.title"),
            message: String(localized: "perm.input.message"),
            paneName: String(localized: "perm.input.pane"),
            isGranted: { InputMonitoringAccess.current == .granted },
            request: { InputMonitoringAccess.request() },
            settingsURL: InputMonitoringAccess.settingsURL,
            onChange: { access = InputMonitoringAccess.current })
    }
}

/// Aviso del permiso "Accesibilidad" (botones y scroll por software).
struct AccessibilityBanner: View {
    var onRecheck: () -> Void

    var body: some View {
        PermissionBanner(
            title: String(localized: "perm.ax.title"),
            message: String(localized: "perm.ax.message"),
            paneName: String(localized: "perm.ax.pane"),
            isGranted: { EventTapController.isTrusted },
            request: { EventTapController.requestTrust(); return EventTapController.isTrusted },
            settingsURL: EventTapController.accessibilitySettingsURL,
            onChange: onRecheck)
    }
}

/// Banner común de permisos.
///
/// macOS solo muestra el diálogo del permiso **una vez**: si ya se decidió, o si el registro de
/// privacidad (TCC) corresponde a otra firma de la app (cada compilación ad-hoc tiene una firma
/// distinta), `IOHIDRequestAccess` / `AXIsProcessTrustedWithOptions` devuelven `false` sin mostrar
/// nada. Por eso, si el permiso no se concede en ~1 s, se abre Ajustes del Sistema y se muestran
/// los pasos. El estado se vuelve a comprobar cada 2 s y al volver a primer plano.
private struct PermissionBanner: View {
    let title: String
    let message: String
    let paneName: String
    let isGranted: () -> Bool
    let request: () -> Bool
    let settingsURL: URL
    let onChange: () -> Void

    @State private var showSteps = false
    private let poll = Timer.publish(every: 2, on: .main, in: .common).autoconnect()

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Label(title, systemImage: "lock.shield").font(.headline)
            Text(message).font(.callout).foregroundStyle(.secondary).fixedSize(horizontal: false, vertical: true)
            HStack {
                Button(String(localized: "perm.allow"), action: allow).keyboardShortcut(.defaultAction)
                Button(String(localized: "perm.openSettings")) { NSWorkspace.shared.open(settingsURL); showSteps = true }
            }
            .controlSize(.small)

            if showSteps {
                VStack(alignment: .leading, spacing: 4) {
                    Text(String(format: String(localized: "perm.steps.header %@"), paneName)).font(.callout.weight(.semibold))
                    Text(String(localized: "perm.steps.1")).font(.callout)
                    Text(String(localized: "perm.steps.2")).font(.callout)
                    Text(String(localized: "perm.steps.3")).font(.callout)
                    Text(String(localized: "perm.steps.4")).font(.callout).foregroundStyle(.secondary)
                }
                .fixedSize(horizontal: false, vertical: true)
                HStack {
                    Button(String(localized: "perm.showInFinder")) {
                        NSWorkspace.shared.activateFileViewerSelecting([Bundle.main.bundleURL])
                    }
                    Button(String(localized: "perm.relaunch")) { AppRelauncher.relaunch() }
                }
                .controlSize(.small)
            }
        }
        .padding(12)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(.orange.opacity(0.12), in: RoundedRectangle(cornerRadius: 10))
        .onReceive(poll) { _ in recheck() }
        .onReceive(NotificationCenter.default.publisher(for: NSApplication.didBecomeActiveNotification)) { _ in recheck() }
    }

    private func allow() {
        if request() { onChange(); return }
        // Si el diálogo del sistema no aparece (ya se decidió o la firma cambió), llevar a Ajustes.
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) {
            guard !isGranted() else { onChange(); return }
            NSWorkspace.shared.open(settingsURL)
            showSteps = true
        }
    }

    private func recheck() {
        if isGranted() { onChange() }
    }
}

/// Reinicia Cheddar (algunos permisos de macOS solo se aplican tras reabrir la app).
enum AppRelauncher {
    static func relaunch() {
        let task = Process()
        task.executableURL = URL(fileURLWithPath: "/bin/sh")
        // Espera a que este proceso termine y vuelve a abrir el bundle.
        task.arguments = ["-c", "sleep 1; /usr/bin/open -n \"$0\"", Bundle.main.bundlePath]
        try? task.run()
        NSApp.terminate(nil)
    }
}
