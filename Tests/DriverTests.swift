// Pruebas sin dependencias: parsers de cada driver y comportamiento sin dispositivos.
// Ejecutar con `make test`.
import CoreGraphics
import Foundation

@main
enum DriverTests {
    static var failures = 0

    static func check(_ condition: Bool, _ message: String, line: Int = #line) {
        if condition { print("  ✓ \(message)") } else { failures += 1; print("  ✗ \(message) (línea \(line))") }
    }

    static func main() {
        print("AJAZZ SONiX 8K")
        check(AjazzSonix8KDriver.parse([0, 0, 0x64, 1, 1, 1, 2])?.percent == 100, "frame real 00 00 64 → 100 %")
        check(AjazzSonix8KDriver.parse([0, 0, 0, 0, 0, 0, 0]) == nil, "0 % = sin dato")
        check(AjazzSonix8KDriver.parse([0x05, 0xAD, 0x04, 0, 0, 0, 0]) == nil, "frame transitorio rechazado")

        print("AJAZZ Compx")
        var compx = [UInt8](repeating: 0, count: 33)
        compx[0] = 0x0C; compx[2] = 0x20; compx[6] = 0x10; compx[0x12] = 57; compx[0x13] = 1
        check(AjazzCompxDriver.parse(compx) == BatteryReading(percent: 57, charging: true), "57 % cargando")
        compx[6] = 0
        check(AjazzCompxDriver.parse(compx) == nil, "longitud 0 = sin dato")

        print("AJAZZ XCTECH")
        var info = [UInt8](repeating: 0, count: 32)
        info[0] = 0x10; info[2] = 0x01; info[3] = 0x0A; info[4...7] = [0x4D, 0x36, 0x32, 0x30]; info[13] = 96
        let x = AjazzXctechDriver.parse(info)
        check(x?.percent == 96 && x?.deviceName == "AJAZZ M620", "device info M620 96 %")
        check(AjazzXctechDriver.parse([0xC0, 0x01, 87, 0])?.percent == 87, "push C0 01 87")
        check(AjazzXctechDriver.parse([0xC0, 0x00, 50]) == nil, "C0 00 = eco, no batería")

        print("Attack Shark")
        check(AttackSharkDriver.parse([3, 0x55, 0x40, 1, 72], productID: 0xFA60)
              == BatteryReading(percent: 72, charging: false, deviceName: "Attack Shark X11"), "X11 72 %")
        check(AttackSharkDriver.parse([3, 0x10, 0x40, 1, 9], productID: 0xFA60)?.percent == 90, "X6/R1 en decenas")
        check(AttackSharkDriver.parse([3, 0x55, 0x01, 0, 0], productID: 0xFA60) == nil, "parpadeo de enlace ignorado")
        // Frames reales citados: X8 Pro `03 08 40 01 41` = 65 % (Wireless-Device-Battery-Monitor,
        // misc_mice.cpp) y X8 SE `03 02 40 01 50` = 80 % (su test incott_driver_test.cpp).
        check(AttackSharkDriver.parse([3, 0x08, 0x40, 1, 0x41], productID: 0xFA65)
              == BatteryReading(percent: 65, charging: false, deviceName: "Attack Shark X8 Pro"), "X8 Pro 65 %")
        check(AttackSharkDriver.parse([3, 0x02, 0x40, 1, 0x50], productID: 0xFA60)?.deviceName == "Attack Shark X8 SE",
              "X8 SE 80 % con nombre")
        // X8 Plus = código de modelo 0x06 (tablas de BatteryTray y BrimDeck); frame sintético.
        check(AttackSharkDriver.parse([3, 0x06, 0x40, 3, 42], productID: 0xFA60)
              == BatteryReading(percent: 42, charging: true, deviceName: "Attack Shark X8 Plus"), "X8 Plus 42 % cargando")
        check(AttackSharkDriver.parse([3, 0x06, 0x43, 1, 30], productID: 0xFA60)?.percent == 30, "frame 0x43 aceptado")
        check(AttackSharkDriver.matches(vendorID: 0x1D57, productID: 0xFA60, usagePage: 0x000A, usage: 0), "1D57:FA60 página 000A")
        check(AttackSharkDriver.matches(vendorID: 0x1D57, productID: 0xFA62, usagePage: 0x000A, usage: 0), "1D57:FA62 página 000A")
        check(AttackSharkDriver.matches(vendorID: 0x1D57, productID: 0x2126, usagePage: 0x000A, usage: 0), "X8 Pro por cable 1D57:2126")
        check(AttackSharkDriver.matches(vendorID: 0x1D57, productID: 0xFA65, usagePage: 0xFF00, usage: 1), "FA65 firmware vendor FF00:0001")
        check(!AttackSharkDriver.matches(vendorID: 0x1D57, productID: 0xFA60, usagePage: 0x0001, usage: 2), "colección de mouse ignorada")

        print("Logitech")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 4200) == 100, "4200 mV → 100 %")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 3800) == 50, "3800 mV → 50 %")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 3400) == 0, "3400 mV → 0 %")

        print("Razer")
        let r = RazerDriver.makeReport(transaction: 0x1F, commandClass: 0x07, command: 0x80, dataSize: 0x02)
        check(r.count == 90 && r[1] == 0x1F && r[6] == 0x07 && r[7] == 0x80, "estructura del report")
        check(r[88] == r[2..<88].reduce(0, ^), "CRC = XOR bytes 2…87")

        print("SteelSeries (rivalcfg / HaloBattery)")
        check(SteelSeriesDriver.parseAerox([0xD2, 0x04], command: 0xD2) == BatteryReading(percent: 15, charging: false),
              "Aerox 9 'd2 04' → 15 % (captura de HaloBattery #79)")
        check(SteelSeriesDriver.parseAerox([0x92, 0x95], command: 0x92) == BatteryReading(percent: 100, charging: true),
              "bit 7 = cargando, paso 21 → 100 %")
        check(SteelSeriesDriver.parseAerox([0x00, 0xD2, 0x0B], command: 0xD2)?.percent == 50, "report ID 00 delante tolerado")
        check(SteelSeriesDriver.parseAerox([0xD2, 0x00], command: 0xD2) == nil, "nivel 0 = dormido, no 0 %")
        check(SteelSeriesDriver.parseAerox([0x92, 0x05], command: 0xD2) == nil, "eco de otro comando rechazado")
        check(SteelSeriesDriver.parseRival([50, 0, 1]) == BatteryReading(percent: 50, charging: true), "Rival 3 (forma rivalcfg)")
        check(SteelSeriesDriver.parseRival([0xAA, 70, 0, 0]) == BatteryReading(percent: 70, charging: false), "Rival 3 (forma con eco)")
        check(SteelSeriesDriver.parseRival([50, 0, 7]) == nil, "byte de carga inválido rechazado")
        check(SteelSeriesDriver.models[0x1838]?.name == "SteelSeries Aerox 3 Wireless", "PID 1038:1838 → Aerox 3 Wireless")

        print("HyperX")
        let haste: [UInt8] = [0x51, 0, 0, 0x09, 0x4E, 0x00, 0x0A, 0x1B, 0x00, 0x92, 0x0F, 0x02, 0x04]
        check(HyperXDriver.parseHaste(haste) == BatteryReading(percent: 78, charging: false), "Haste: heartbeat 51 … 4e 00 → 78 %")
        check(HyperXDriver.parseHaste([0x51, 0, 0, 0x02, 0xEC, 0xAC]) == nil, "Haste: '02 ec ac' = sin datos")
        check(HyperXDriver.parseNgenuity([0x51, 0x02, 85, 1]) == BatteryReading(percent: 85, charging: true), "Haste 2: 51 02 85 01")
        check(HyperXDriver.parseNgenuity([0x51, 0x02, 85, 0xFF])?.charging == nil, "Haste 2: estado FF = carga desconocida")
        check(HyperXDriver.models[0x028E] != nil && HyperXDriver.models[0x0F98] != nil, "PIDs 03F0:028E y 03F0:0F98")

        print("Glorious / LAMZU Maya X (Sinowealth)")
        check(SinowealthDriver.parse([0xA1, 0, 2, 2, 0, 0x83, 0, 41]) == BatteryReading(percent: 41, charging: false),
              "a1 … 83 00 29 → 41 %")
        check(SinowealthDriver.parse([0, 0xA1, 0, 2, 2, 0, 0x83, 1, 36])?.charging == true, "con report ID delante, cargando")
        check(SinowealthDriver.parse([0xA4, 0, 2, 2, 0, 0x83, 0, 50]) == nil, "A4 dormido rechazado")
        check(SinowealthDriver.parse([0xA1, 0, 2, 8, 2, 0, 1, 0xFF]) == nil, "frame de SignalRGB (sin 83) rechazado")
        check(SinowealthDriver.glorious.models[0x2022] == "Glorious Model O Wireless", "PID 258A:2022 → Model O")
        check(SinowealthDriver.lamzuMayaX.models[0x001E] == "LAMZU Maya X", "PID 373E:001E → Maya X")

        print("Compx (Pulsar / VXE / ATK / LAMZU / VGN / Zaopin)")
        let request = CompxDriver.makeRequest(command: 0x04)
        check(request.count == 17 && request[0] == 0x08 && request[1] == 0x04 && request[16] == 0x49,
              "petición 08 04 … 49 (0x55 − 0x0C)")
        let pulsarID: [UInt8] = [0x10, 0, 0, 0, 0x03, 0x57, 0x1A, 0xE4, 0, 0, 0, 0, 0, 0, 0]
        check(CompxDriver.checksum(pulsarID[...]) == 0xE5, "checksum del frame real de Pulsar (… e5)")
        var reply: [UInt8] = [0x04, 0, 0, 0, 0x02, 0x5F, 0x01, 0x10, 0x3B, 0, 0, 0, 0, 0, 0]
        reply.append(CompxDriver.checksum(reply[...]))
        check(CompxDriver.parse([0x08] + reply) == BatteryReading(percent: 95, charging: true), "VXE R1 PRO: 95 % cargando")
        var bad = reply; bad[15] &+= 1
        check(CompxDriver.parse([0x08] + bad) == nil, "checksum incorrecto rechazado")
        check(CompxDriver.vxe.models[CompxDriver.key(0x3554, 0xF58A)] != nil, "PID 3554:F58A → VXE")
        check(CompxDriver.pulsar.models[CompxDriver.key(0x3710, 0x5406)] != nil, "PID 3710:5406 → Pulsar")
        // Attack Shark X8 Ultra (rescue-whale, PROTOCOL.md): mismo paquete; respuesta 04: dato 0 = %, dato 1 = 01 cargando.
        var x8u: [UInt8] = [0x04, 0, 0, 0, 0x02, 75, 0x01, 0, 0, 0, 0, 0, 0, 0, 0]
        x8u.append(CompxDriver.checksum(x8u[...]))
        check(CompxDriver.parse([0x08] + x8u) == BatteryReading(percent: 75, charging: true), "X8 Ultra: 75 % cargando")
        check(CompxDriver.attackShark.matches(vendorID: 0x3554, productID: 0xFB44, usagePage: 0xFF02, usage: 1),
              "3554:FB44 (receptor 8K X8 Ultra) con cualquier usage")
        check(CompxDriver.attackShark.matches(vendorID: 0x3554, productID: 0xFB43, usagePage: 0xFF02, usage: 2), "3554:FB43 por cable")
        check(CompxDriver.generic.matches(vendorID: 0x3554, productID: 0xFB99, usagePage: 0xFF02, usage: 2),
              "genérico atrapa otro PID 3554 con FF02/2")
        check(!CompxDriver.generic.matches(vendorID: 0x3554, productID: 0xFB99, usagePage: 0xFF02, usage: 1),
              "genérico exige usage 2")
        check(CompxDriver.all.firstIndex { $0.brand == "Attack Shark" }! < CompxDriver.all.firstIndex { $0.brand == "Compx" }!,
              "Attack Shark antes que el genérico")

        print("Ninjutso Sora V3")
        check(NinjutsoDriver.parseValue([6, 0x12, 0, 0, 1, 0, 1, 0, 80], command: 0x12) == 80, "06 12 … 50 → 80 %")
        check(NinjutsoDriver.parseValue([6, 0x11, 0, 0, 1, 0, 1, 0, 1], command: 0x12) == nil, "comando distinto rechazado")

        print("Darmoshark (Nordic)")
        check(DarmosharkDriver.makeRequest(wireless: false)[63] == 30, "checksum cable = 30 (doc)")
        let rx = DarmosharkDriver.makeRequest(wireless: true)
        check(rx[0] == 0x41 && rx.reduce(0) { $0 + Int($1) } % 256 == 0xA1, "receptor: 0x41 y suma 0xA1")
        var dms = [UInt8](repeating: 0, count: 64); dms[0] = 0x41; dms[3] = 1; dms[6] = 63
        check(DarmosharkDriver.parse(dms)?.percent == 63, "formato legacy: nivel en byte 6")
        dms[6] = 0x15; dms[7] = 0x19; dms[11] = 63
        check(DarmosharkDriver.parse(dms)?.percent == 63, "formato v2: nivel en byte 11")

        print("Medir DPI")
        let dpi = DPIMath.dpi(counts: 3150, distance: 10, unit: .centimeters)
        check(dpi.map { abs($0 - 800.1) < 0.1 } == true && dpi.map { DPIMath.rounded($0) } == 800, "3150 cuentas en 10 cm → 800 DPI")
        check(DPIMath.dpi(counts: 6400, distance: 4, unit: .inches) == 1600, "6400 cuentas en 4 in → 1600 DPI")
        check(DPIMath.rounded(1624) == 1600 && DPIMath.rounded(1626) == 1650, "redondeo a pasos de 50")
        check(DPIMath.dominantCounts(x: -3150, y: 120) == 3150, "eje dominante (dirección negativa)")
        check(DPIMath.dpi(counts: 0, distance: 10, unit: .centimeters) == nil, "sin movimiento = sin resultado")
        check(DPIMath.dpi(counts: 100, distance: 0, unit: .centimeters) == nil, "distancia 0 rechazada")
        check(DPIMath.average([790, 800, 810]) == 800, "promedio de 3 mediciones")
        check((DPIMath.spread([780, 800, 820]) ?? 0) > 0.049, "dispersión relativa")

        print("Ajustes por software")
        let defaults = ExtraButton.defaults
        check(ButtonMapper.binding(forButton: 2, in: defaults) == nil, "botón 3 predeterminado pasa sin cambios")
        check(ButtonMapper.binding(forButton: 3, in: defaults)?.action == .back, "botón 4 → Atrás por defecto")
        check(ButtonMapper.binding(forButton: 0, in: defaults) == nil, "clic izquierdo nunca se intercepta")
        let back = ButtonBinding(action: .back).keyStroke
        check(back?.keyCode == 33 && back?.flags == .maskCommand, "Atrás = ⌘[")
        check(ButtonBinding(action: .forward).keyStroke?.keyCode == 30, "Adelante = ⌘]")
        let custom = ButtonBinding(action: .customShortcut,
                                   shortcut: KeyShortcut(keyCode: 0, modifiers: CGEventFlags.maskControl.rawValue | 0x100, display: "⌃A"))
        check(custom.keyStroke?.flags == .maskControl, "atajo personalizado: solo modificadores válidos")
        check(ButtonBinding(action: .customShortcut).passesThrough, "atajo sin grabar = no interceptar")
        check(ButtonMapper.binding(forButton: 4, in: [4: ButtonBinding(action: .disabled)])?.action == .disabled, "Desactivar se intercepta")

        let wheel = ScrollDelta(lines: 1, fixed: 1, point: 10)
        check(ScrollTransform.apply(wheel, options: ScrollOptions()) == wheel, "scroll sin cambios")
        check(ScrollTransform.apply(wheel, options: ScrollOptions(invert: true)) == ScrollDelta(lines: -1, fixed: -1, point: -10), "invertir")
        check(ScrollTransform.apply(wheel, options: ScrollOptions(speed: 3)) == ScrollDelta(lines: 3, fixed: 3, point: 30), "velocidad ×3")
        check(ScrollTransform.apply(wheel, options: ScrollOptions(speed: 0.25)).lines == 1, "velocidad baja no se come el clic")
        let accelerated = ScrollDelta(lines: -7, fixed: -6.8, point: -70)
        check(ScrollTransform.apply(accelerated, options: ScrollOptions(linear: true, lines: 3)) == ScrollDelta(lines: -3, fixed: -3, point: -30),
              "lineal: 3 líneas fijas, conserva el signo")
        check(ScrollTransform.apply(ScrollDelta(lines: 0, fixed: 0, point: 0), options: ScrollOptions(invert: true)).lines == 0, "evento vacío intacto")

        check(PointerMath.fixed(0.6875) == 45056, "aceleración 0,6875 = 45056 (valor de macOS)")
        check(PointerMath.resolution(forSensitivity: 1) == PointerMath.defaultResolution, "sensibilidad ×1 = 400 dpi")
        check(PointerMath.resolution(forSensitivity: 2) == 200 * 65536, "sensibilidad ×2 = 200 dpi")

        let thousand: [Double] = (0..<3000).map { (i: Int) -> Double in Double(i) / 1000 }
        let polling = PollingMath.analyze(thousand)
        check(polling?.nearest == 1000 && abs((polling?.average ?? 0) - 1000) < 1, "3000 reports en 3 s → 1000 Hz")
        let jittery: [Double] = (0..<1200).map { (i: Int) -> Double in
            let base = Double(i) / 500
            return i % 2 == 0 ? base + 0.0003 : base
        }
        check(PollingMath.analyze(jittery)?.nearest == 500, "500 Hz con jitter")
        check(PollingMath.analyze([0, 0.1]) == nil, "muy pocos reports = sin resultado")
        check(PollingMath.nearestStandard(7400) == 8000 && PollingMath.nearestStandard(130) == 125, "frecuencia estándar más cercana")

        print("Sin dispositivos / timeouts")
        let manager = DeviceManager(includeExperimental: true)
        let start = Date()
        let mice = manager.detect()
        check(Date().timeIntervalSince(start) < 2, "detección rápida (\(mice.count) mouse(s))")
        if let sonix = manager.allDevices().first(where: { $0.vendorID == 0x3151 && $0.usagePage == 0xFFFF }),
           let channel = HIDChannel(sonix) {
            let t = Date()
            let none: Int? = channel.listen(timeout: 0.4) { _ in nil }
            let elapsed = Date().timeIntervalSince(t)
            check(none == nil && elapsed < 1.0, String(format: "listen() respeta el timeout (%.2f s)", elapsed))
        } else {
            print("  – sin receptor AJAZZ conectado: se omite la prueba de timeout real")
        }

        print(failures == 0 ? "\nTodas las pruebas pasaron." : "\n\(failures) prueba(s) fallaron.")
        exit(failures == 0 ? 0 : 1)
    }
}
