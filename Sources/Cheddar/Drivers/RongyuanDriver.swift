import Foundation

/// Receptores 2.4 GHz de la plataforma Rongyuan / ROYUAN (RY): AJAZZ "2.4G 8K" (AJ159 Pro,
/// AJ179 Pro, AJ159 APEX…), Attack Shark R3, Akko, MonsGeek, VGN y muchas otras marcas.
///
/// Un receptor guarda la batería del mouse **y** del teclado emparejados, y una sola consulta
/// de estado devuelve ambos (solo lectura):
/// - `SET_FEATURE` id 0 con `[0xF7, 0…]` (64 bytes) en la colección `0xFFFF/0x0002`,
///   esperar ~40 ms y `GET_FEATURE` id 0.
/// - macOS entrega el report sin el byte de report ID, así que la respuesta es
///   `<puedeLeer> <% teclado> <% mouse> <teclado offline> <mouse offline> <puedeEnviar> …`
///   (en Windows/hidapi todo va desplazado un byte por el `00` del report ID).
/// - "offline" = 1: no hay nada en ese slot o el mouse está dormido; el receptor sigue
///   informando el último nivel del mouse mientras duerme. La carga no viene en el status: con el
///   AJ159 Pro el frame es idéntico con y sin cable (`00 00 20 01 00 01 02`), así que no se lee.
///
/// Fuentes: qu1ncky/BatteryTray (MIT, `src/providers/rongyuan.rs`, tomado del web driver de
/// ATTACK SHARK, probado en el R3 `3151:402D`) y krisgfx9/Wireless-Device-Battery-Monitor
/// (GPL-3, solo hechos: AJ179 Pro y AJ159 APEX probados). Probado en Cheddar: AJ159 Pro con
/// receptor `3151:402D` → `00 00 64 01 01 01 02` = mouse 100 %, sin teclado, mouse dormido.
struct RongyuanDriver: BatteryDriver {
    let id: String
    let displayName: String
    let brand: String
    let status: DriverStatus
    /// Claves `VID << 16 | PID` de los receptores que cubre esta instancia.
    let receivers: Set<Int>
    /// Además, cualquier receptor `0x3151` cuyo producto diga "8K" (AJAZZ).
    let acceptsAjazz8KName: Bool

    static func key(_ vid: Int, _ pid: Int) -> Int { vid << 16 | pid }

    /// El receptor probado en hardware. Lo comparten el AJAZZ AJ159 Pro, el AJ179 Pro y el
    /// Attack Shark R3: el status no dice qué mouse es (ver `modelName`). Conserva el id
    /// histórico para no perder las preferencias guardadas.
    static let verified = RongyuanDriver(
        id: "ajazz-sonix-8k", displayName: "2.4G 8K receiver (Rongyuan)", brand: "AJAZZ / Attack Shark",
        status: .verified, receivers: [key(0x3151, 0x402D)], acceptsAjazz8KName: false)

    /// Resto de receptores Rongyuan del web driver (lista de BatteryTray, MIT), sin probar aquí.
    static let others = RongyuanDriver(
        id: "rongyuan", displayName: "2.4G receiver (Rongyuan)", brand: "Rongyuan",
        status: .experimental, receivers: receiverKeys.subtracting(verified.receivers), acceptsAjazz8KName: true)

    static let all: [RongyuanDriver] = [verified, others]

    /// Receptores que el web driver de ATTACK SHARK / Akko lee con esta consulta
    /// (BatteryTray `RECEIVERS`, MIT). Incluye receptores de teclado: ver `keyboardReceivers`.
    static let receiverKeys: Set<Int> = [
        0x0DB0197E, 0x0DB08E9A, 0x145F0376, 0x145F038D, 0x14A5C045, 0x25AA2008, 0x25AA4008, 0x25AA4018, 0x31514011,
        0x31514014, 0x31514017, 0x31514021, 0x31514027, 0x3151402D, 0x31514038, 0x31515006, 0x31515007, 0x31515008,
        0x31515020, 0x31515026, 0x3151502B, 0x31515031, 0x31515037, 0x31515038, 0x3151503D, 0x3151503F, 0x31515040,
        0x31515042, 0x31515045, 0x3151504B, 0x3151504E, 0x31515050, 0x31515052, 0x31515055, 0x3151505A, 0x342DE3E0,
        0x342DE3E1, 0x342DE3E2, 0x342DE3E6, 0x342DE3E7, 0x342DE3E8, 0x342DE3F5, 0x342DE3F6, 0x342DE3F7, 0x342DE3FB,
        0x342DE3FC, 0x342DE3FD, 0x347AA302, 0x347AA305, 0x374AA205, 0x374AA217, 0x374AA220, 0x374AA223, 0x374AA226,
        0x374AA229, 0x374AA234, 0x374AA237, 0x374AA251, 0x374AA263, 0x374AA268, 0x374AA311, 0x374AA314, 0x374AA319,
        0x374AA322, 0x374AA329, 0x374AA355, 0x379A1804, 0x379A1807, 0x38A90002, 0x38EE0000, 0x38EE0002, 0x38EE0039,
        0x391D1A04, 0x391D1A08, 0x391D1A0E, 0x391D1A13, 0x391D1A25, 0x391D1A2B, 0x391D1A34, 0x391D2017, 0x391D2A05,
        0x39AB7000, 0x39AB7003, 0x39AB7006, 0x39AB7007, 0x39AB7008, 0x39AB7009, 0x38EE0004,
    ]

    /// Receptores documentados como de teclado (BatteryTray / Wireless-Device-Battery-Monitor):
    /// no se listan como mouse aunque usen el mismo protocolo.
    static let keyboardReceivers: Set<Int> = [
        key(0x3151, 0x4011), key(0x3151, 0x5006), key(0x3151, 0x5026), key(0x3151, 0x5038), key(0x3151, 0x5055),
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard info.usagePage == 0xFFFF, info.usage == 0x0002 else { return false }
        let k = Self.key(info.vendorID, info.productID)
        guard !Self.keyboardReceivers.contains(k),
              !info.product.localizedCaseInsensitiveContains("keyboard") else { return false }
        if receivers.contains(k) { return true }
        // El VID 0x3151 también lo usan teclados AJAZZ: por nombre, solo los receptores "8K".
        return acceptsAjazz8KName && info.vendorID == 0x3151 && info.product.uppercased().contains("8K")
            && !Self.verified.receivers.contains(k)
    }

    /// El status no identifica el mouse. Se deduce del nombre que el receptor da de sí mismo:
    /// el del R3 se llama "2.4G Wireless Mouse" y el de AJAZZ "AJAZZ 2.4G 8K" (BatteryTray, issue #22).
    /// En `3151:402D` "AJAZZ 2.4G 8K" lo usan tanto el AJ159 Pro como el AJ179 Pro: se muestra
    /// como AJ159 Pro (el modelo probado aquí).
    func modelName(for info: HIDDeviceInfo) -> String? {
        Self.modelName(vendorID: info.vendorID, productID: info.productID, product: info.product)
    }

    static func modelName(vendorID: Int, productID: Int, product: String) -> String? {
        let upper = product.uppercased()
        switch key(vendorID, productID) {
        case key(0x3151, 0x402D):
            if upper.contains("AJAZZ") { return "AJAZZ AJ159 Pro" }
            if upper.contains("ATTACK SHARK") || brand(of: product).isEmpty { return "Attack Shark R3" }
            return "\(brand(of: product)) (2.4G receiver)"
        case key(0x3151, 0x5007):
            return "AJAZZ AJ159 APEX (base 8K)"
        default:
            let b = brand(of: product)
            return b.isEmpty ? nil : "\(b) (2.4G receiver)"
        }
    }

    /// Nombre del producto sin palabras de enlace: "AJAZZ 2.4G 8K" → "AJAZZ", "2.4G Wireless Mouse" → "".
    static func brand(of product: String) -> String {
        let noise: Set<String> = ["2.4G", "2.4GHZ", "8K", "4K", "2K", "1K", "RECEIVER", "WIRELESS", "DONGLE", "USB", "MOUSE"]
        return product.split(separator: " ").filter { !noise.contains($0.uppercased()) }.joined(separator: " ")
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        for _ in 0..<3 {
            var poll = [UInt8](repeating: 0, count: 64)
            poll[0] = 0xF7
            channel.setFeature(reportID: 0, poll)
            usleep(40_000)
            if let frame = channel.getFeature(reportID: 0, length: 64), let reading = Self.parse(frame) {
                return reading
            }
            usleep(150_000)
        }
        return nil
    }

    /// Slot del mouse de la respuesta (macOS, sin report ID). Un 0 significa "sin dato", no 0 %.
    static func parse(_ r: [UInt8]) -> BatteryReading? {
        guard r.count >= 6, r[0] <= 1, r[1] <= 100, r[3] <= 1, r[4] <= 1, (1...100).contains(r[2]) else { return nil }
        return BatteryReading(percent: Int(r[2]), charging: nil)
    }
}

/// AJAZZ AJ159 Pro conectado al Mac por cable de datos **sin** su receptor: deja el 2.4G y aparece
/// como dispositivo USB propio, `3151:4026` "AJAZZ AJ159 PRO" (medido en Cheddar; la colección
/// vendor `0xFFFF/0x0002` va en su propia interfaz). Por cable no hay consulta de batería, así
/// que se muestra cargando y sin nivel, como hace qu1ncky/BatteryTray (MIT,
/// `src/providers/rongyuan.rs`, `WIRED_MICE`). No se envía nada al mouse.
///
/// Con el receptor conectado el mouse sigue en 2.4G aunque el cable lo cargue, no aparece por USB
/// y el receptor no informa la carga (frame idéntico con y sin cable): ese caso no se puede ver.
/// Se exige "AJ159" en el nombre porque otros mouses Rongyuan solo de cable (sin batería) podrían
/// compartir el PID.
struct RongyuanWiredDriver: BatteryDriver {
    let id = "rongyuan-wired"
    let displayName = "AJAZZ AJ159 Pro (cable)"
    let brand = "AJAZZ"
    let status = DriverStatus.verified

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x3151 && info.productID == 0x4026 && info.usagePage == 0xFFFF && info.usage == 0x0002
            && info.product.localizedCaseInsensitiveContains("AJ159")
    }

    func modelName(for info: HIDDeviceInfo) -> String? { "AJAZZ AJ159 Pro" }

    /// Su interfaz HID incluye una colección de teclado (macros), pero es un mouse.
    func kind(for info: HIDDeviceInfo) -> DeviceKind? { .mouse }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? { BatteryReading(percent: 0, charging: true, levelKnown: false) }
}
