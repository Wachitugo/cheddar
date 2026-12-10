// Pruebas sin dependencias: parsers de cada driver y comportamiento sin dispositivos.
// Ejecutar con `make test`.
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

        print("Logitech")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 4200) == 100, "4200 mV → 100 %")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 3800) == 50, "3800 mV → 50 %")
        check(LogitechHIDPPDriver.percent(fromMillivolts: 3400) == 0, "3400 mV → 0 %")

        print("Razer")
        let r = RazerDriver.makeReport(transaction: 0x1F, commandClass: 0x07, command: 0x80, dataSize: 0x02)
        check(r.count == 90 && r[1] == 0x1F && r[6] == 0x07 && r[7] == 0x80, "estructura del report")
        check(r[88] == r[2..<88].reduce(0, ^), "CRC = XOR bytes 2…87")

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
