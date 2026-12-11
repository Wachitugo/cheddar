import Foundation

/// Receptores Compx / Nordic de la familia "web driver" (ATK HUB, Pulsar, VXE, LAMZU, VGN,
/// Zaopin, Teevolution, Scyrox, HATOR, Redragon, Corsair Sabre v2 Pro…), colección vendor `0xFF02` / usage `0x0002`, report ID `0x08`.
///
/// Protocolo documentado por sizzlins/vxe-mouse-battery (MIT, verificado en VXE R1 PRO) y
/// HaloBattery (MIT, confirmado en Pulsar X2 CrazyLight Mini, VXE R1 Pro Max, VGN Dragonfly,
/// LAMZU Atlantis V2, ATK X1 Pro, Teevolution Terra Pro), de andrewrabert/python-pulsar-mouse-tool
/// y el driver `hid-pulsar` del kernel Linux. PIDs adicionales de la tabla de
/// ferloom/Wireless-Device-Battery-Monitor (GPL-3.0: solo hechos, `src/drivers/compx*.rs`).
///
/// - Output report `08` + paquete de 16 bytes: `<cmd> <status> <addr lo> <addr hi> <len>
///   <payload ×10> <checksum>`, con `checksum = 0x55 - (0x08 + suma(bytes 0…14))`.
/// - `GetBatteryLevel` = comando `0x04`, sin payload.
/// - Respuesta (input report `08`): `04 00 00 00 02 <nivel> <carga> <mV hi> <mV lo> …`
///   (`<carga>`: 0 descargando, 1 cargando, 2 llena).
/// - Pulsar (VID `0x3710`): el comando `0x10` (ReadCIDMID) devuelve `<cid> <mid>` en los bytes 5–6;
///   con `cid = 87` el `mid` identifica el modelo detrás del receptor compartido (tabla del web
///   driver de Pulsar, vía HaloBattery `providers/pulsar_models.py`).
struct CompxDriver: BatteryDriver {
    var id: String { customID ?? "compx-\(brand.lowercased().replacingOccurrences(of: " ", with: "-"))" }
    var displayName: String { "\(brand) (receptor Compx)" }
    let brand: String
    let status = DriverStatus.experimental

    /// Clave `VID << 16 | PID` → nombre. Vacío = cualquier PID de `vendorIDs` (familia genérica).
    let models: [Int: String]
    let vendorIDs: Set<Int>
    /// Acepta cualquier usage dentro de la página `0xFF02` (fuentes que solo filtran por página).
    var anyUsage = false
    /// Id explícito cuando la marca no lo distingue (varias marcas en una tabla).
    var customID: String? = nil

    static func key(_ vid: Int, _ pid: Int) -> Int { vid << 16 | pid }

    static let pulsar = CompxDriver(brand: "Pulsar", models: [
        key(0x3710, 0x5406): "Pulsar (8K Dongle Gen.2)",
        key(0x3710, 0x5501): "Pulsar (8K Link)",
        key(0x3710, 0x5504): "Pulsar (receptor inalámbrico)",
        key(0x3710, 0x3414): "Pulsar X2 CrazyLight Mini",
        key(0x3710, 0x3415): "Pulsar TenZ",
        key(0x3710, 0x3510): "Pulsar X2N CrazyLight",
        key(0x3554, 0xF508): "Pulsar X2 V2 / X2H / Xlite V3 (1K)",
        key(0x3554, 0xF509): "Pulsar X2 V2 / X2H / Xlite V3 (4K)",
        key(0x3554, 0xF507): "Pulsar X2 V2 / X2H / Xlite V3",
    ], vendorIDs: [])

    static let vxe = CompxDriver(brand: "VXE / ATK", models: [
        key(0x3554, 0xF58A): "VXE Dragonfly R1 Pro / Pro Max",
        key(0x3554, 0xF58C): "VXE Dragonfly R1 Pro / Pro Max",
        key(0x3554, 0xF58E): "VXE R1 SE+",
        key(0x3554, 0xF58F): "VXE R1 SE+",
        key(0x373B, 0x1085): "VXE R1 SE+",
        key(0x373B, 0x1272): "VXE R1 Pro",
        key(0x373B, 0x1273): "VXE R1 Pro Max",
        key(0x373B, 0x104D): "VXE MAD R",
        key(0x373B, 0x1040): "VXE MAD R",
        key(0x373B, 0x103F): "VXE MAD R",
        key(0x373B, 0x101A): "ATK X1 Pro",
        key(0x373B, 0x1286): "ATK X1 Ultimate",
        key(0x373B, 0x101B): "ATK Fire X 8K",
        key(0x373B, 0x1278): "ATK (receptor 8K)",
        key(0x373B, 0x111A): "ATK U2 Ultra (receptor 8K)",
        key(0x373B, 0x11B6): "ATK A9 Ultimate",
        key(0x373B, 0x11D9): "ATK A9 Ultimate",
        key(0x373B, 0x10C9): "ATK A9 SE",
        key(0x373B, 0x1279): "ATK A9 Air+",
        key(0x373B, 0x11F4): "ATK Dragonfly A9 NB Ultra",
    ], vendorIDs: [])

    static let lamzu = CompxDriver(brand: "LAMZU", models: [
        key(0x3554, 0xF50D): "LAMZU Atlantis V2",
        key(0x3554, 0xF510): "LAMZU Atlantis / Thorn (4K)",
        key(0x3554, 0xF50F): "LAMZU Atlantis / Thorn",
    ], vendorIDs: [])

    static let vgn = CompxDriver(brand: "VGN", models: [
        key(0x3554, 0xF505): "VGN Dragonfly 4K",
        key(0x3554, 0xF506): "VGN Dragonfly 4K",
        key(0x3554, 0xF503): "VGN / ATK Dragonfly F1",
        key(0x3554, 0xFB50): "VGN Dragonfly F1 SE",
        key(0x3554, 0xF50B): "VGN Dragonfly",
        key(0x3554, 0xFB3E): "VGN Dragonfly F2 Pro Max / Y2 Ultra",
        key(0x3554, 0xFB49): "VGN Dragonfly F2 Ultra+",
        key(0x3554, 0xFB4A): "VGN UFO Pro",
        key(0x3554, 0xFB4B): "VGN UFO Ultra",
        key(0x3554, 0xFB52): "VGN Y2 Master",
        key(0x3554, 0xFB54): "VGN Y2 Pro Max",
        key(0x3554, 0xFB56): "VGN F2 Master",
        key(0x3554, 0xFB58): "VGN Dragonfly",
        key(0x391D, 0x102D): "VGN Dragonfly F2 MasterGT",
        key(0x391D, 0x1039): "VGN Dragonfly 3 Mini SE+",
        key(0x391D, 0x1A05): "VGN Dragonfly",
        key(0x391D, 0x1A1A): "VGN Dragonfly 3 MasterGT",
        key(0x391D, 0x1A2F): "VGN Dragonfly Y2 V2 MasterGT",
        key(0x391D, 0x1A30): "VGN Dragonfly F2 Turbo",
        key(0x391D, 0x1A31): "VGN Dragonfly F2 Turbo+",
        key(0x391D, 0x1A32): "VGN Dragonfly F1 V2 SE+",
    ], vendorIDs: [])

    static let zaopin = CompxDriver(brand: "Zaopin", models: [
        key(0x3554, 0xF527): "Zaopin Z2 4K",
        key(0x3554, 0xF524): "Zaopin Z2 (1K)",
        key(0x3554, 0xF526): "Zaopin Z2 4K",
    ], vendorIDs: [])

    static let teevolution = CompxDriver(brand: "Teevolution", models: [
        key(0x3554, 0xF523): "Teevolution Terra Pro",
        key(0x3554, 0xF520): "Teevolution Terra Pro",
    ], vendorIDs: [])

    /// Attack Shark X8 Ultra y R11 Ultra (cable `FB43`, receptor 8K `FB44`, compartido). Mismo
    /// paquete `08 04 …` y la misma respuesta (byte 5 = %, byte 6 = cargando), según rescue-whale
    /// (LaRataRene, MIT, PROTOCOL.md, probado en X8 Ultra) y HaloBattery (`attackshark_r11.py`,
    /// confirmado en un R11 Ultra). La fuente solo filtra por usage page `FF02`, así que no se
    /// exige usage `0x0002`.
    static let attackShark = CompxDriver(brand: "Attack Shark", models: [
        key(0x3554, 0xFB43): "Attack Shark X8 Ultra / R11 Ultra",
        key(0x3554, 0xFB44): "Attack Shark X8 Ultra / R11 Ultra",
    ], vendorIDs: [], anyUsage: true)

    /// AJAZZ con receptor Compx: AJ199 4K (`F567`) y AJ179 V2 (`F514`), de la tabla de ferloom.
    static let ajazz = CompxDriver(brand: "AJAZZ", models: [
        key(0x3554, 0xF567): "AJAZZ AJ199 4K",
        key(0x3554, 0xF514): "AJAZZ AJ179 V2",
    ], vendorIDs: [])

    /// HATOR (VID `0x379A`): Quasar 3 / Pulsar 3.
    static let hator = CompxDriver(brand: "HATOR", models: [
        key(0x379A, 0x3328): "HATOR Quasar 3 PRO",
        key(0x379A, 0x0CEC): "HATOR Quasar 3 Ultra",
        key(0x379A, 0x3319): "HATOR Quasar 3 Ultima",
        key(0x379A, 0x0CF0): "HATOR Quasar 3WL",
        key(0x379A, 0x3308): "HATOR Quasar 3UL",
        key(0x379A, 0x3901): "HATOR Pulsar 3 Ultra",
        key(0x379A, 0x3904): "HATOR Pulsar 3 PRO",
    ], vendorIDs: [])

    /// Otras marcas sobre el mismo receptor, cada una con su PID documentado.
    static let others = CompxDriver(brand: "Compx", models: [
        key(0x3554, 0xF5F7): "Scyrox V6 / V8",
        key(0x3554, 0xF5F6): "Scyrox V6 / V8",
        key(0x3554, 0xF5DF): "Cougar Revenger Pro 4K",
        key(0x3554, 0xF5DE): "Cougar Revenger Pro 4K",
        key(0x3554, 0xF5DC): "Cougar Revenger Pro",
        key(0x3554, 0xF57C): "Kysona M600",
        key(0x3554, 0xF57D): "Kysona M600",
        // 3770:0300 (receptor 8K) lo lee SinowealthDriver.hitscan (trama medida por ferloom).
        key(0x3770, 0x0200): "Hitscan Hyperlight",
        key(0x3770, 0x0100): "Hitscan Hyperlight",
        key(0x35BB, 0xD3FA): "HECATE (cable)",
        key(0x35BB, 0xD3FC): "HECATE (cable)",
        key(0x35BB, 0xD3FD): "HECATE (cable)",
        key(0x1B1C, 0x2B2A): "Corsair Sabre v2 Pro Ultralight",
        key(0x1B1C, 0x2B34): "Corsair Sabre v2 Pro MG",
        key(0x3554, 0xF5D5): "Redragon M991 / K1NG Max",
        key(0x3554, 0xF55D): "Redragon M916 Pro / M913",
        key(0x3554, 0xF55E): "Redragon M991 (cable)",
        key(0x3662, 0x2012): "Pwnage Symm 3",
        key(0x046A, 0x0330): "CHERRY XTRFY (receptor Compx)",
        key(0x3299, 0x00A7): "ENDORFY LIV Plus Wireless",
        key(0x3738, 0x00B0): "ENDORFY LIV Wireless",
        key(0x3554, 0xF5BC): "Dark Project ME5 Pro",
        key(0x3554, 0xF53E): "Dark Project Nexus",
        key(0x3554, 0xF54B): "GravaStar Mercury X",
        key(0x3554, 0xF575): "GravaStar Mercury X",
        key(0x3554, 0xF548): "GravaStar Mercury M1 Pro",
        key(0x3554, 0xFB5C): "Kreo Anzu",
        key(0x3554, 0xFB16): "Lofree Hypace",
        key(0x3554, 0xFB14): "Lofree Hypace",
        key(0x3554, 0xF539): "Ardor Gaming Alpha",
        key(0x3554, 0xF5C4): "Ardor Gaming Phantom Pro",
        key(0x3554, 0xF52D): "Ardor Gaming Phantom Pro V2",
        key(0x3554, 0xF5CC): "Force One Phantom PRO",
        key(0x3554, 0xF5CA): "Force One Phantom PRO",
        key(0x3554, 0xFB08): "IO Aurora",
        key(0x3554, 0xFB3F): "IO Aurora Pro",
        key(0x3554, 0xFB5A): "Red Square Kiro",
        key(0x3554, 0xFB23): "DELUX (receptor Compx)",
        key(0x3554, 0xFB2A): "Akko (receptor Compx)",
        key(0x3554, 0xF5AC): "MpandaMouse 4K",
        key(0x3554, 0xF5E4): "Monka (receptor Compx)",
    ], vendorIDs: [], customID: "compx-others")

    /// Cualquier otro receptor de estos fabricantes con la misma colección.
    static let generic = CompxDriver(brand: "Compx", models: [:], vendorIDs: [0x3554, 0x373B, 0x3710, 0x391D, 0x379A])

    /// Receptores de teclado con la misma colección `FF02:0002` que nunca se consultan: `3554:FA09`
    /// (AULA F75 y otros teclados Compx; HaloBattery #247, ferloom `compx.rs`). El receptor
    /// compartido `3554:FB40` lo descarta el tamaño de reporte (20 bytes en los teclados AULA).
    static let keyboardReceivers: Set<Int> = [key(0x3554, 0xFA09)]

    static let all: [CompxDriver] = [pulsar, vxe, lamzu, vgn, zaopin, teevolution, attackShark, ajazz, hator, others, generic]

    static let reportID: UInt8 = 0x08
    static let packetLength = 16
    /// Receptores de teclado (AULA, `3554:FB40`) usan la misma página con reports de 20 bytes: la
    /// familia genérica solo acepta el tamaño exacto del paquete (16, o 17 contando el report ID).
    static let genericOutputSizes = 16...17

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard info.maxOutputReportSize >= Self.packetLength else { return false }
        if models.isEmpty, !Self.genericOutputSizes.contains(info.maxOutputReportSize) { return false }
        return matches(vendorID: info.vendorID, productID: info.productID, usagePage: info.usagePage, usage: info.usage)
    }

    /// Matching puro (testeable sin hardware), sin el tamaño de reporte.
    func matches(vendorID: Int, productID: Int, usagePage: Int, usage: Int) -> Bool {
        guard usagePage == 0xFF02, anyUsage || usage == 0x0002,
              !Self.keyboardReceivers.contains(Self.key(vendorID, productID)) else { return false }
        if models.isEmpty { return vendorIDs.contains(vendorID) }
        return models[Self.key(vendorID, productID)] != nil
    }

    func modelName(for info: HIDDeviceInfo) -> String? {
        models[Self.key(info.vendorID, info.productID)] ?? (models.isEmpty ? "Mouse con receptor Compx" : nil)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        let request = Self.makeRequest(command: 0x04)
        for _ in 0..<2 {
            let reading: BatteryReading? = channel.listen(timeout: 0.6, send: {
                channel.setOutput(reportID: Self.reportID, request)
            }, accept: Self.parse)
            if var reading {
                if info.vendorID == 0x3710, let name = Self.pulsarModel(channel) { reading.deviceName = name }
                return reading
            }
        }
        return nil
    }

    /// Pregunta al mouse Pulsar su modelo (solo lectura, comando `0x10`).
    private static func pulsarModel(_ channel: HIDChannel) -> String? {
        let request = makeRequest(command: 0x10)
        let ids: (cid: UInt8, mid: UInt8)? = channel.listen(timeout: 0.4, send: {
            channel.setOutput(reportID: reportID, request)
        }, accept: parseModel)
        guard let ids else { return nil }
        return PulsarModels.name(cid: ids.cid, mid: ids.mid)
    }

    static func checksum(_ packet: ArraySlice<UInt8>) -> UInt8 {
        UInt8(truncatingIfNeeded: 0x55 - (Int(reportID) + packet.reduce(0) { $0 + Int($1) }))
    }

    /// `08` + paquete de 16 bytes con checksum.
    static func makeRequest(command: UInt8) -> [UInt8] {
        var packet = [UInt8](repeating: 0, count: packetLength)
        packet[0] = command
        packet[15] = checksum(packet[0..<15])
        return [reportID] + packet
    }

    /// Paquete de 16 bytes sin el report ID (acepta la respuesta con o sin él), con checksum válido.
    private static func packet(_ raw: [UInt8]) -> [UInt8]? {
        let p = raw.first == reportID && raw.count >= packetLength + 1 ? Array(raw.dropFirst()) : raw
        guard p.count >= packetLength, p[15] == checksum(p[0..<15]) else { return nil }
        return p
    }

    static func parse(_ raw: [UInt8]) -> BatteryReading? {
        guard let p = packet(raw), p[0] == 0x04, p[1] == 0x00, p[5] <= 100 else { return nil }
        let charging: Bool? = p[6] <= 2 ? p[6] != 0 : nil
        return BatteryReading(percent: Int(p[5]), charging: charging)
    }

    /// Respuesta a ReadCIDMID: `10 00 00 00 <len ≥ 2> <cid> <mid> …`.
    static func parseModel(_ raw: [UInt8]) -> (cid: UInt8, mid: UInt8)? {
        guard let p = packet(raw), p[0] == 0x10, p[1] == 0x00, p[4] >= 2 else { return nil }
        return (p[5], p[6])
    }
}

/// Nombres de los mouses Pulsar de la generación XS-1 según el id de modelo que informa el
/// propio mouse (tabla `devicename.json` del web driver de Pulsar, customer id 87; entrada =
/// model id − 1), tal como la publica HaloBattery (MIT, `providers/pulsar_models.py`).
enum PulsarModels {
    static let customerID: UInt8 = 87

    private static let table: [(String, [UInt8])] = [
        ("Pulsar X2 CrazyLight Mini", [1, 2, 3, 4, 5, 6, 9, 10, 12, 13, 14, 15, 16, 43, 44, 82, 85, 86, 95, 96, 130, 131, 132]),
        ("Pulsar X2 CrazyLight Medium", [27, 70, 79, 80, 81, 83, 84, 87, 88, 89, 90, 109]),
        ("Pulsar X2 CrazyLight 5th Anniversary Edition", [41]),
        ("Pulsar X2 CrazyLight WildScape Desert Edition", [42]),
        ("Pulsar X2 CrazyLight 2 Mini", [139, 146]),
        ("Pulsar X2 CrazyLight 2 Medium", [140, 147]),
        ("Pulsar X2H CrazyLight Mini", [23, 24, 97, 117]),
        ("Pulsar X2H CrazyLight Medium", [29, 76, 98, 119]),
        ("Pulsar X2N CrazyLight Mini", [25, 26, 105]),
        ("Pulsar X2N CrazyLight Medium", [77, 78, 106]),
        ("Pulsar X2N CrazyLight 2 Mini", [137]),
        ("Pulsar X2N CrazyLight 2 Medium", [138, 150, 151]),
        ("Pulsar X2F CrazyLight", [126]),
        ("Pulsar X3 CrazyLight Mini", [19, 20, 102]),
        ("Pulsar X3 CrazyLight Medium", [72, 73, 103]),
        ("Pulsar X3 LHD CrazyLight Mini", [21, 22]),
        ("Pulsar X3 LHD CrazyLight Medium", [74, 75, 104]),
        ("Pulsar Xlite CrazyLight Mini", [17, 18, 116]),
        ("Pulsar Xlite CrazyLight Medium", [34, 71, 118]),
        ("Pulsar X2 Mini By You XS-1", [28]),
        ("Pulsar X2H Medium By You XS-1", [30]),
        ("Pulsar X2A Medium By You XS-1", [31]),
        ("Pulsar X2A Mini By You XS-1", [32]),
        ("Pulsar Xlite Mini By You XS-1", [33]),
        ("Pulsar Xlite Large By You XS-1", [35]),
        ("Pulsar Lab. X2F", [36, 67]),
        ("Pulsar eS FS-1", [91, 127, 128, 129]),
        ("Pulsar Feinmann F01", [101]),
        ("Pulsar TenZ", [7, 8, 37, 40]),
        ("Pulsar TenZ 2.0", [107, 123]),
        ("Pulsar TenZ Signature Edition 2.0", [110, 122]),
        ("Pulsar ZywOo The Chosen Mouse Gen.2", [68, 69, 100]),
        ("Pulsar ZywOo The Chosen Mouse Gen.3", [133, 134, 135, 136]),
        ("Pulsar JV-X", [38]),
        ("Pulsar Susanto-X", [39]),
        ("Pulsar Susanto-X 2.0", [112, 120, 124, 125]),
        ("Pulsar BUZZ-X", [92]),
        ("Pulsar STA-X", [93]),
        ("Pulsar CARPE-X", [94]),
        ("Pulsar Jinggg-X", [99]),
        ("Pulsar X VSPO!", [11] + Array(45...66)),
    ]

    static let names: [UInt8: String] = {
        var map: [UInt8: String] = [:]
        for (name, ids) in table { for id in ids { map[id] = name } }
        return map
    }()

    static func name(cid: UInt8, mid: UInt8) -> String? {
        cid == customerID ? names[mid] : nil
    }
}
