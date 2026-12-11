import Foundation

/// Attack Shark (X11, X8 SE / Plus / Pro, X3, X6, R1, V3 Pro, G3…) con receptor Xenta `1D57:FA60`
/// (y su variante `FA62`), el receptor "8K" `1D57:FA65` y el mouse por cable (`FA55` X11, `2126`
/// X8 Pro, `2155`, `2015` IO Nova SE), que manda los mismos frames.
///
/// Protocolo pasivo documentado por Attack-Shark-Battery-KDE y attackshark-battery-windows
/// (ambos MIT), BatteryTray (qu1ncky, MIT, `src/providers/xenta.rs`) y BrimDeck (MoFeng2223,
/// Apache-2.0, `DeviceProtocols.cs`): la colección de usage page `0x000A` empuja cada ~2 s un
/// input report `03 MM 40 ST NN` (MM = modelo; byte 2 = `40`, `41` o `43`; ST: 01 batería,
/// 02 conectado, 03 cargando; NN = %). Una firmware del receptor `FA65` lo manda en la colección
/// vendor `FF00:0001`. No se envía nada al dispositivo. El X6/R1 (MM = 0x10) informa en decenas.
struct AttackSharkDriver: BatteryDriver {
    let id = "attack-shark-xenta"
    let displayName = "Attack Shark (Xenta receiver)"
    let brand = "Attack Shark"
    let status = DriverStatus.experimental

    static let vendorID = 0x1D57
    /// Receptores 2.4 GHz.
    static let receiverIDs: Set<Int> = [0xFA60, 0xFA62, 0xFA65]
    /// El mouse conectado por cable: FA55 X11, 2126 X8 Pro, 2155, 2015 IO Nova SE.
    static let wiredIDs: Set<Int> = [0xFA55, 0x2126, 0x2155, 0x2015]
    static let batteryFrames: Set<UInt8> = [0x40, 0x41, 0x43]

    /// Código de modelo (byte 1 del frame) → nombre. Tabla de BatteryTray y BrimDeck.
    static let modelNames: [UInt8: String] = [
        0x01: "Attack Shark X3 Pro", 0x02: "Attack Shark X8 SE", 0x04: "Attack Shark G3",
        0x06: "Attack Shark X8 Plus", 0x07: "Attack Shark X11 SE", 0x08: "Attack Shark X8 Pro",
        0x0E: "Attack Shark G3 Pro", 0x10: "Attack Shark X6 / R1", 0x24: "Attack Shark V6",
        0x47: "IO Nova SE", 0x4D: "Attack Shark X3", 0x4E: "Attack Shark X3 Max",
        0x55: "Attack Shark X11", 0x85: "Attack Shark X6", 0xB1: "Attack Shark X1",
        0xBE: "Attack Shark X11 Pro", 0xE5: "Attack Shark V3 Pro", 0xE8: "Attack Shark X11 SE",
        0xEA: "Attack Shark V3",
    ]

    func matches(_ info: HIDDeviceInfo) -> Bool {
        Self.matches(vendorID: info.vendorID, productID: info.productID, usagePage: info.usagePage, usage: info.usage)
    }

    /// Matching puro (testeable sin hardware).
    static func matches(vendorID: Int, productID: Int, usagePage: Int, usage: Int) -> Bool {
        guard vendorID == Self.vendorID,
              receiverIDs.contains(productID) || wiredIDs.contains(productID) else { return false }
        if usagePage == 0x000A { return true }
        // Una firmware del receptor 8K manda los frames en la colección vendor FF00:0001.
        return productID == 0xFA65 && usagePage == 0xFF00 && usage == 0x0001
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // Se necesitan dos frames iguales seguidos: tras reconectar puede llegar un 100 % falso.
        // La colección 000A usa el report ID 03; en macOS puede compartir interfaz con el teclado y
        // el mouse (IOKit entrega el ID en el byte 0), así que se filtra por él.
        var frames: [BatteryReading] = []
        let confirmed: BatteryReading? = channel.listen(timeout: 5.5, reportID: 0x03) { raw in
            guard let reading = Self.parse(raw, productID: info.productID) else { return nil }
            frames.append(reading)
            return frames.count >= 2 && frames[frames.count - 2] == reading ? reading : nil
        }
        if let confirmed { return confirmed }
        guard let last = frames.last else { return nil }
        if frames.count == 1 && last.percent == 100 && last.charging == false { return nil }
        return last
    }

    /// Modelos verificados en hardware real, por (receptor, código de modelo).
    /// - `1D57:FA60` + `0x06` = Attack Shark X8 Plus, verificado por @FCollante (issue #1).
    static let verifiedModels: Set<[Int]> = [[0xFA60, 0x06]]

    static func parse(_ r: [UInt8], productID: Int) -> BatteryReading? {
        guard r.count >= 5, r[0] == 0x03, batteryFrames.contains(r[2]), r[3] <= 0x03, r[4] <= 100 else { return nil }
        let model = r[1]
        var percent = Int(r[4])
        if productID == 0xFA60, model == 0x10, percent <= 10 { percent *= 10 }
        guard percent > 0 else { return nil }
        return BatteryReading(percent: percent, charging: r[3] == 0x03, deviceName: modelNames[model],
                              verified: verifiedModels.contains([productID, Int(model)]))
    }
}
