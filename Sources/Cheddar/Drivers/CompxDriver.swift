import Foundation

/// Receptores Compx / Nordic de la familia "web driver" (ATK HUB, Pulsar, VXE, LAMZU, VGN,
/// Zaopin, Teevolution…), colección vendor `0xFF02` / usage `0x0002`, report ID `0x08`.
///
/// Protocolo documentado por sizzlins/vxe-mouse-battery (MIT, verificado en VXE R1 PRO) y
/// HaloBattery (MIT, confirmado en Pulsar X2 CrazyLight Mini, VXE R1 Pro Max, VGN Dragonfly,
/// LAMZU Atlantis V2, ATK X1 Pro, Teevolution Terra Pro), de andrewrabert/python-pulsar-mouse-tool:
///
/// - Output report `08` + paquete de 16 bytes: `<cmd> <status> <addr lo> <addr hi> <len>
///   <payload ×10> <checksum>`, con `checksum = 0x55 - (0x08 + suma(bytes 0…14))`.
/// - `GetBatteryLevel` = comando `0x04`, sin payload.
/// - Respuesta (input report `08`): `04 00 00 00 02 <nivel> <carga> <mV hi> <mV lo> …`
///   (`<carga>`: 0 descargando, 1 cargando, 2 llena).
struct CompxDriver: BatteryDriver {
    var id: String { "compx-\(brand.lowercased().replacingOccurrences(of: " ", with: "-"))" }
    var displayName: String { "\(brand) (receptor Compx)" }
    let brand: String
    let status = DriverStatus.experimental

    /// Clave `VID << 16 | PID` → nombre. Vacío = cualquier PID de `vendorIDs` (familia genérica).
    let models: [Int: String]
    let vendorIDs: Set<Int>
    /// Acepta cualquier usage dentro de la página `0xFF02` (fuentes que solo filtran por página).
    var anyUsage = false

    static func key(_ vid: Int, _ pid: Int) -> Int { vid << 16 | pid }

    static let pulsar = CompxDriver(brand: "Pulsar", models: [
        key(0x3710, 0x5406): "Pulsar (8K Dongle Gen.2)",
        key(0x3710, 0x3414): "Pulsar X2 CrazyLight Mini",
        key(0x3710, 0x3510): "Pulsar X2N CrazyLight",
        key(0x3554, 0xF508): "Pulsar X2 V2 Mini",
        key(0x3554, 0xF507): "Pulsar X2 V2 Mini",
    ], vendorIDs: [])

    static let vxe = CompxDriver(brand: "VXE / ATK", models: [
        key(0x3554, 0xF58A): "VXE R1 Pro / Pro Max",
        key(0x3554, 0xF58C): "VXE R1 Pro Max",
        key(0x3554, 0xF58F): "VXE R1",
        key(0x373B, 0x1272): "VXE R1 Pro",
        key(0x373B, 0x1273): "VXE R1 Pro Max",
        key(0x373B, 0x1085): "VXE R1 SE+",
        key(0x373B, 0x101A): "ATK X1 Pro",
        key(0x373B, 0x101B): "ATK Fire X 8K",
    ], vendorIDs: [])

    static let lamzu = CompxDriver(brand: "LAMZU", models: [
        key(0x3554, 0xF50D): "LAMZU Atlantis V2",
        key(0x3554, 0xF50F): "LAMZU Atlantis / Thorn",
    ], vendorIDs: [])

    static let vgn = CompxDriver(brand: "VGN", models: [
        key(0x3554, 0xF505): "VGN Dragonfly",
        key(0x3554, 0xF506): "VGN Dragonfly",
    ], vendorIDs: [])

    static let zaopin = CompxDriver(brand: "Zaopin", models: [
        key(0x3554, 0xF527): "Zaopin Z2 4K",
        key(0x3554, 0xF526): "Zaopin Z2 4K",
    ], vendorIDs: [])

    static let teevolution = CompxDriver(brand: "Teevolution", models: [
        key(0x3554, 0xF523): "Teevolution Terra Pro",
        key(0x3554, 0xF520): "Teevolution Terra Pro",
    ], vendorIDs: [])

    /// Attack Shark X8 Ultra (cable `FB43`, receptor 8K `FB44`). Mismo paquete `08 04 …` y la
    /// misma respuesta (byte 5 = %, byte 6 = cargando), según rescue-whale (LaRataRene, MIT,
    /// PROTOCOL.md, probado en X8 Ultra con firmware 3.00 / receptor 2.02). La fuente solo
    /// filtra por usage page `FF02`, así que no se exige usage `0x0002`.
    static let attackShark = CompxDriver(brand: "Attack Shark", models: [
        key(0x3554, 0xFB43): "Attack Shark X8 Ultra",
        key(0x3554, 0xFB44): "Attack Shark X8 Ultra",
    ], vendorIDs: [], anyUsage: true)

    /// Cualquier otro receptor de estos fabricantes con la misma colección.
    static let generic = CompxDriver(brand: "Compx", models: [:], vendorIDs: [0x3554, 0x373B, 0x3710])

    static let all: [CompxDriver] = [pulsar, vxe, lamzu, vgn, zaopin, teevolution, attackShark, generic]

    static let reportID: UInt8 = 0x08
    static let packetLength = 16

    func matches(_ info: HIDDeviceInfo) -> Bool {
        guard info.maxOutputReportSize >= Self.packetLength else { return false }
        return matches(vendorID: info.vendorID, productID: info.productID, usagePage: info.usagePage, usage: info.usage)
    }

    /// Matching puro (testeable sin hardware), sin el tamaño de reporte.
    func matches(vendorID: Int, productID: Int, usagePage: Int, usage: Int) -> Bool {
        guard usagePage == 0xFF02, anyUsage || usage == 0x0002 else { return false }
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
            if let reading { return reading }
        }
        return nil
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

    static func parse(_ raw: [UInt8]) -> BatteryReading? {
        let p = raw.first == reportID && raw.count >= packetLength + 1 ? Array(raw.dropFirst()) : raw
        guard p.count >= packetLength, p[0] == 0x04, p[1] == 0x00,
              p[15] == checksum(p[0..<15]), p[5] <= 100 else { return nil }
        let charging: Bool? = p[6] <= 2 ? p[6] != 0 : nil
        return BatteryReading(percent: Int(p[5]), charging: charging)
    }
}
