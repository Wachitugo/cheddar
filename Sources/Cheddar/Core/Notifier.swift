import Foundation
import UserNotifications

/// Envía un aviso por mouse cuando la batería cruza el umbral, y se re-arma al recuperarse.
final class Notifier {
    private var disarmed = Set<String>()

    func requestAuthorization(_ completion: @escaping (Bool) -> Void = { _ in }) {
        UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound]) { granted, _ in
            DispatchQueue.main.async { completion(granted) }
        }
    }

    func evaluate(mouseID: String, name: String, kind: DeviceKind = .mouse, reading: BatteryReading, threshold: Int, enabled: Bool) {
        if reading.percent > threshold || reading.charging == true {
            disarmed.remove(mouseID)
            return
        }
        guard enabled, !disarmed.contains(mouseID) else { return }
        disarmed.insert(mouseID)
        let content = UNMutableNotificationContent()
        content.title = L("Low battery")
        content.subtitle = kind.title
        content.body = L("%@ is at %@%%. Plug it in to charge.", name, "\(reading.percent)")
        content.sound = .default
        UNUserNotificationCenter.current().add(
            UNNotificationRequest(identifier: "low-battery-\(mouseID)", content: content, trigger: nil))
    }

    /// Avisa de una versión nueva, solo si el usuario ya autorizó las notificaciones
    /// (no pide permiso por su cuenta para no molestar).
    func notifyUpdate(version: String) {
        let center = UNUserNotificationCenter.current()
        center.getNotificationSettings { settings in
            guard settings.authorizationStatus == .authorized || settings.authorizationStatus == .provisional else { return }
            let content = UNMutableNotificationContent()
            content.title = L("Cheddar update available")
            content.body = L("Version %@ is ready. Open it from the Cheddar menu.", version)
            center.add(UNNotificationRequest(identifier: "update-\(version)", content: content, trigger: nil))
        }
    }
}
