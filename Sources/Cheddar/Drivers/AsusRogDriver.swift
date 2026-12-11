import Foundation

/// ASUS ROG / TUF inalámbricos por su receptor 2.4 GHz o por cable (VID `0x0B05`).
///
/// Protocolo de G-Helper (seerge/g-helper, GPL-3.0, solo hechos: `AsusMouse.cs` y los modelos)
/// tal como lo documenta HaloBattery (MIT, `providers/asus.py`). Colección vendor (página
/// ≥ `0xFF00`) de la interfaz 0, reports de 64 bytes sin report ID:
/// - Petición `12 07` + ceros (batería).
/// - Respuesta `12 07 …`: byte 4 = batería (porcentaje, o 0…4 en modelos antiguos ×25 %), byte 9 ≠ 0
///   cargando. `FF AA` = comando desconocido; batería 0 sin cargar = mouse en reposo (sin lectura).
/// No incluye el receptor ROG OMNI ni los auriculares (otro protocolo).
struct AsusRogDriver: BatteryDriver {
    let id = "asus-rog"
    let displayName = "ASUS ROG / TUF"
    let brand = "ASUS"
    let status = DriverStatus.experimental

    /// PID → (nombre, escala por pasos 0…4).
    static let models: [Int: (name: String, steps: Bool)] = [
        0x1A72: ("ROG Gladius III Aimpoint", false), 0x1A70: ("ROG Gladius III Aimpoint", false),
        0x1B0C: ("ROG Gladius III Eva 2", false), 0x1B0A: ("ROG Gladius III Eva 2", false),
        0x197F: ("ROG Gladius III Wireless", false), 0x197D: ("ROG Gladius III Wireless", false),
        0x1A1A: ("ROG Chakram X", false), 0x1A18: ("ROG Chakram X", false),
        0x1A94: ("ROG Harpe Ace Aim Lab Edition", false), 0x1A92: ("ROG Harpe Ace Aim Lab Edition", false),
        0x1A68: ("ROG Keris Wireless Aimpoint", false), 0x1A66: ("ROG Keris Wireless Aimpoint", false),
        0x1979: ("ROG Spatha X", false), 0x1977: ("ROG Spatha X", false),
        0x19F4: ("TUF Gaming M4 Wireless", false),
        0x1A8D: ("TX Gaming Mouse", false),
        0x1AF5: ("TX Gaming Mouse Mini", false), 0x1AF3: ("TX Gaming Mouse Mini", false),
        0x1C5A: ("TX Gaming Mouse Mini Miku", false),
        0x1C57: ("TUF Gaming Mini Miku Edition", false), 0x1C56: ("TUF Gaming Mini Miku Edition", false),
        0x18E5: ("ROG Chakram", true), 0x18E3: ("ROG Chakram", true),
        0x1960: ("ROG Keris Wireless", true), 0x195E: ("ROG Keris Wireless", true),
        0x1A59: ("ROG Keris EVA Edition", true), 0x1A57: ("ROG Keris EVA Edition", true),
        0x1908: ("ROG Pugio II", true), 0x1906: ("ROG Pugio II", true),
        0x1949: ("ROG Strix Impact II Wireless", true), 0x1947: ("ROG Strix Impact II Wireless", true),
    ]
    static let length = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0x0B05 && Self.models[info.productID] != nil
            && info.isVendorDefined && info.maxOutputReportSize >= Self.length
    }

    func modelName(for info: HIDDeviceInfo) -> String? { Self.models[info.productID].map { "ASUS \($0.name)" } }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let model = Self.models[info.productID], let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: Self.length)
        request[0] = 0x12
        request[1] = 0x07
        for _ in 0..<3 {
            // `.some(nil)` = el mouse rechazó el comando (`FF AA`): no se reintenta.
            let outcome: BatteryReading?? = channel.listen(timeout: 0.3, send: { channel.setOutput(reportID: 0, request) }) { raw in
                Self.isError(raw) ? .some(nil) : Self.parse(raw, steps: model.steps).map { .some($0) }
            }
            if let outcome { return outcome }
        }
        return nil
    }

    private static func body(_ raw: [UInt8]) -> ArraySlice<UInt8> {
        raw.count > 2 && raw[0] == 0 && raw[1] != 0 ? raw.dropFirst() : raw[...]
    }

    static func isError(_ raw: [UInt8]) -> Bool {
        let r = body(raw)
        return r.count >= 2 && r[r.startIndex] == 0xFF && r[r.startIndex + 1] == 0xAA
    }

    static func parse(_ raw: [UInt8], steps: Bool) -> BatteryReading? {
        let r = Array(body(raw))
        guard r.count >= 10, r[0] == 0x12, r[1] == 0x07 else { return nil }
        let raw = Int(r[4]), charging = r[9] != 0
        if raw == 0 && !charging { return nil }  // en reposo, no vacío
        if steps { return raw <= 4 ? BatteryReading(percent: raw * 25, charging: charging) : nil }
        return raw <= 100 ? BatteryReading(percent: raw, charging: charging) : nil
    }
}
