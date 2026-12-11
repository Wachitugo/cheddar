import Foundation

/// Receptores Sinowealth con la consulta de batería por feature report de 64 bytes:
/// Glorious Model O / O- / D / D- Wireless y serie 2 (VID `0x258A`), LAMZU Maya X y Attack Shark
/// R5 / R6 / R8 / M5 Ultra (VID `0x373E`), Hitscan Hyperlight (VID `0x3770`),
/// WLmouse Beast X / X Max / X Mini Pro (VID `0x36A7`, incconutwo/mouse-battery-tray, MIT; trama real
/// del Beast X Max por cable: `a1 00 02 02 00 83 01 60` = 96 %, cargando) y G-Wolves con el
/// "IsNewProtocol" de su web driver mouse.xyz (VID `0x33E4`, receptor 8K compartido `3854`).
///
/// Documentado por HaloBattery (MIT, confirmado en Model O, O- y Maya X), Ryu-CZ/
/// hid-glorious-battery y korkje/mxw; reimplementado desde la descripción:
/// - SET_FEATURE report 0: `00 00 02 02 00 83` + ceros (64 bytes), esperar ~100 ms.
/// - GET_FEATURE report 0: `A1 00 02 02 00 83 <carga> <nivel> …`.
///   Byte 0: `A1` despierto, `A2` despertando, `A4` dormido; solo `A1` es una lectura válida.
/// - El feature report es un buzón compartido: si otra app (p. ej. SignalRGB) escribe en él,
///   la respuesta no trae `83` y se descarta.
/// - Serie 2 de Glorious (Model O 2, D 2 PRO, O PRO): mismos PIDs que lista
///   Rodrigo-200/GloriousBatteryMonitor-Go y ferloom/Wireless-Device-Battery-Monitor (GPL-3.0,
///   solo hechos, `glorious.rs`).
/// - Attack Shark R5/R6/R8/M5 Ultra: misma consulta `02 02 00 83`, recuperada del web driver por
///   mohammed-just/attack-shark-r6-cli (`r6ctl.py`, solo hechos) y HaloBattery
///   (`attackshark_r5.py`); algunas firmwares mandan `<nivel> <carga>` en vez de `<carga> <nivel>`,
///   por eso `swappable` acepta ambos órdenes cuando uno de los dos bytes es 0/1.
/// - Hitscan Hyperlight: misma consulta según ferloom (`hitscan.rs`, medido en un Hyperlight X:
///   `00 A1 00 02 02 00 83 00 59` = 89 %).
struct SinowealthDriver: BatteryDriver {
    var id: String { "sinowealth-\(brand.lowercased())" }
    let displayName: String
    let brand: String
    let status = DriverStatus.experimental

    let vendorID: Int
    let models: [Int: String]
    let usagePages: Set<Int>
    /// Acepta `<nivel> <carga>` además de `<carga> <nivel>` (Attack Shark Ultra).
    var swappable = false

    static let glorious = SinowealthDriver(displayName: "Glorious (Sinowealth)", brand: "Glorious", vendorID: 0x258A, models: [
        0x2022: "Glorious Model O Wireless", 0x2011: "Glorious Model O Wireless",
        0x2024: "Glorious Model O- Wireless", 0x2013: "Glorious Model O- Wireless",
        0x2023: "Glorious Model D Wireless", 0x2012: "Glorious Model D Wireless",
        0x2025: "Glorious Model D- Wireless", 0x2014: "Glorious Model D- Wireless",
        0x2027: "Glorious Model O PRO Wireless", 0x2033: "Glorious Model O 2 Wireless",
        0x2034: "Glorious Model D 2 PRO", 0x2036: "Glorious Model D 2 PRO", 0x201A: "Glorious Model D 2 PRO",
    ], usagePages: [0xFFFF, 0xFFA0])

    static let lamzuMayaX = SinowealthDriver(displayName: "LAMZU Maya X (Sinowealth)", brand: "LAMZU", vendorID: 0x373E, models: [
        0x001E: "LAMZU Maya X", 0x001C: "LAMZU Maya X",
    ], usagePages: [0xFFFF])

    /// HaloBattery `providers/wlmouse.py` (MIT): receptores 8K/1K y cable, colección FFFF:0000.
    static let wlmouse = SinowealthDriver(displayName: "WLmouse", brand: "WLmouse", vendorID: 0x36A7, models: [
        0xA887: "WLmouse Beast X", 0xA868: "WLmouse Beast X Mini Pro",
        0xA880: "WLmouse Beast X Max", 0xA881: "WLmouse Beast X Max",
    ], usagePages: [0xFFFF])

    /// HaloBattery `providers/gwolves.py` (MIT), desde Config/env-models.json de mouse.xyz.
    /// Solo los modelos con "IsNewProtocol" = 1 (misma consulta `…02 02 00 83`); los de
    /// protocolo antiguo (`00 02 8F …`) quedan fuera hasta poder probarlos.
    static let gwolves = SinowealthDriver(displayName: "G-Wolves", brand: "G-Wolves", vendorID: 0x33E4, models: [
        0x3854: "Mouse G-Wolves (receptor 8K)",
        0x5418: "G-Wolves HTS Plus", 0x5419: "G-Wolves HTS Plus", 0x5219: "G-Wolves HTS Plus Pro",
        0x4718: "G-Wolves Lycan", 0x4719: "G-Wolves Lycan", 0x5618: "G-Wolves HTXU", 0x5619: "G-Wolves HTXU",
        0x3619: "G-Wolves Fenrir Pro", 0x3519: "G-Wolves Fenrir Asym", 0x2719: "G-Wolves HTX Mini",
        0x4219: "G-Wolves WARG",
        0x3808: "G-Wolves HTM Plus", 0x3817: "G-Wolves HTM Plus",
        0x6808: "G-Wolves HSK Pro 2.0", 0x6817: "G-Wolves HSK Pro 2.0",
        0x5608: "G-Wolves HTXU", 0x5617: "G-Wolves HTXU",
        0x3608: "G-Wolves Fenrir Pro", 0x3617: "G-Wolves Fenrir Pro",
    ], usagePages: [0xFFFF, 0xFF00, 0xFF01, 0xFF02])

    static let attackSharkUltra = SinowealthDriver(displayName: "Attack Shark R5/R6/R8/M5 Ultra (Sinowealth)", brand: "Attack Shark", vendorID: 0x373E, models: [
        0x0022: "Attack Shark R6", 0x0021: "Attack Shark R6",
        0x003B: "Attack Shark R8", 0x003A: "Attack Shark R8",
        0x0047: "Attack Shark R5 Ultra", 0x0046: "Attack Shark R5 Ultra",
        0x0050: "Attack Shark M5 Ultra", 0x0051: "Attack Shark M5 Ultra",
    ], usagePages: [0xFF00, 0xFFFF], swappable: true)

    static let hitscan = SinowealthDriver(displayName: "Hitscan (Sinowealth)", brand: "Hitscan", vendorID: 0x3770, models: [
        0x0300: "Hitscan Hyperlight (8K)", 0x0136: "Hitscan Hyperlight X", 0x0194: "Hitscan Hyperlight N",
    ], usagePages: [0xFFFF, 0xFF00])


    static let reportLength = 64

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == vendorID && models[info.productID] != nil
            && usagePages.contains(info.usagePage) && info.maxFeatureReportSize >= Self.reportLength
    }

    func modelName(for info: HIDDeviceInfo) -> String? { models[info.productID] }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        var request = [UInt8](repeating: 0, count: Self.reportLength)
        request.replaceSubrange(0..<6, with: [0x00, 0x00, 0x02, 0x02, 0x00, 0x83])
        for _ in 0..<2 {
            guard channel.setFeature(reportID: 0, request) else { return nil }
            usleep(100_000)
            for _ in 0..<3 {
                if let r = channel.getFeature(reportID: 0, length: Self.reportLength),
                   let reading = Self.parse(r, swappable: swappable) {
                    return reading
                }
                usleep(80_000)
            }
        }
        return nil
    }

    static func parse(_ raw: [UInt8], swappable: Bool = false) -> BatteryReading? {
        // Tolerar un report ID 00 delante (según la plataforma).
        let r = raw.count > 8 && raw[0] == 0 && raw[1] == 0xA1 && raw[6] == 0x83 ? Array(raw.dropFirst()) : raw
        guard r.count >= 8, r[0] == 0xA1, r[5] == 0x83 else { return nil }
        if r[7] <= 100, !swappable || r[6] <= 1 {
            return BatteryReading(percent: Int(r[7]), charging: r[6] != 0)
        }
        if swappable, r[7] <= 1, r[6] <= 100 {
            return BatteryReading(percent: Int(r[6]), charging: r[7] == 1)
        }
        return nil
    }
}
