[English](ADDING_A_DRIVER.md) | **Español** | [Português](ADDING_A_DRIVER.pt-BR.md) | [简体中文](ADDING_A_DRIVER.zh-CN.md)

# Cómo agregar soporte para un mouse

Esta guía explica cómo agregar una marca o un receptor nuevo a Cheddar.

## 1. Identifica el dispositivo

Conecta el receptor, enciende el mouse y ejecuta:

```sh
make build
build/Cheddar.app/Contents/MacOS/Cheddar --list
```

Anota el **VID:PID** y las colecciones (`Page:Usage` y la lista `Collections`; con `--list --verbose` también sale el report descriptor). Casi siempre la batería se consulta por una colección
*vendor* (usage page `0xFF00`–`0xFFFF`), no por la del mouse (`0001:0002`). En macOS una interfaz USB puede tener varias colecciones y solo la primera es la "primaria": la que te interesa puede ser secundaria.

Para ver más detalle (descriptor HID y tamaño de los reports):

```sh
ioreg -r -c IOHIDDevice -l | grep -A40 '"Product" = "NOMBRE DEL RECEPTOR"' \
  | grep -E 'PrimaryUsage|Max.*ReportSize|ReportDescriptor'
```

## 2. Descubre el protocolo

En orden de facilidad:

1. **Busca documentación existente.** Muchos receptores comparten chip entre marcas (SONiX, Compx, Beken, Xenta, XCTECH…).
   Busca el VID:PID en GitHub (`gh search code "0x1d57"`) y en proyectos como Solaar, openrazer, libratbag o
   ajazz-control-center. **No copies código con licencias incompatibles con MIT**: reimplementa a partir de la descripción del protocolo.
2. **Driver web (WebHID).** Si el fabricante tiene un configurador web, ábrelo en Chrome, abre DevTools → Console y
   envuelve las funciones de WebHID para registrar el tráfico:

   ```js
   for (const fn of ['sendReport', 'sendFeatureReport', 'receiveFeatureReport']) {
     const orig = HIDDevice.prototype[fn];
     HIDDevice.prototype[fn] = async function (...args) {
       const r = await orig.apply(this, args);
       console.log(fn, args[0], args[1] && [...new Uint8Array(args[1].buffer ?? args[1])]
         .map(b => b.toString(16).padStart(2, '0')).join(' '), r && new Uint8Array(r.buffer));
       return r;
     };
   }
   ```

   Después recarga la página del driver y busca la consulta que se repite periódicamente (suele ser la de batería).
3. **Driver de Windows + Wireshark/USBPcap.** Instala [USBPcap](https://desowin.org/usbpcap/), captura mientras abres
   el software oficial y filtra con `usb.transfer_type == 0x02 || usbhid.setup.bRequest == 0x09`.
   Compara las capturas variando la batería (por ejemplo, poniendo el mouse a cargar) para identificar el byte del porcentaje.

## 3. Implementa el driver

Crea `Sources/Cheddar/Drivers/MarcaModeloDriver.swift`:

```swift
import Foundation

/// Marca X con receptor Y (`VVVV:PPPP`).
/// Protocolo: <describe la petición y la respuesta, y enlaza la fuente>.
struct MarcaModeloDriver: BatteryDriver {
    let id = "marca-modelo"
    let displayName = "Marca (receptor Y)"
    let brand = "Marca"
    let status = DriverStatus.experimental   // pásalo a .verified solo con prueba en hardware

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0xVVVV && info.productID == 0xPPPP && info.has(page: 0xFF00)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // Petición por feature report…
        channel.setFeature(reportID: 0, [0x01, 0x02] + [UInt8](repeating: 0, count: 62))
        usleep(40_000)
        guard let frame = channel.getFeature(reportID: 0, length: 64) else { return nil }
        return Self.parse(frame)
        // …o por output report con respuesta en un input report:
        // return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0, query) }, accept: Self.parse)
    }

    /// Función pura: fácil de probar en Tests/DriverTests.swift.
    static func parse(_ frame: [UInt8]) -> BatteryReading? {
        guard frame.count > 5, (1...100).contains(frame[5]) else { return nil }
        return BatteryReading(percent: Int(frame[5]), charging: nil)
    }
}
```

Después:

1. Regístralo en `DriverRegistry.all` (`Drivers/BatteryDriver.swift`). Los drivers más específicos van antes.
2. Agrega pruebas del parser en `Tests/DriverTests.swift` usando **frames reales** y ejecuta `make test`.
3. Documenta el protocolo en `docs/PROTOCOL.md` (en inglés) y agrega la fila correspondiente en la tabla de compatibilidad de los README (`README.md` y sus traducciones).
4. Si el driver tiene textos visibles nuevos, usa `L("…")` y agrégalos a los `Localizable.strings` (ver [Traducciones](../CONTRIBUTING.es.md#traducciones)).

### Reglas

- **Solo lectura.** Envía únicamente consultas de estado. Si no sabes qué hace un comando, no lo envíes.
- **Timeouts cortos.** `read()` debe volver en pocos segundos aunque el mouse esté dormido.
- **`matches()` estricto.** Filtra por VID, PID y colección. Varios VID son compartidos entre teclados y mouses. Usa `info.has(page:usage:)`, que revisa todas las colecciones de la interfaz, y no `info.usagePage`, que es solo la primaria.
- **0 ≠ sin dato.** Muchos receptores responden 0 mientras no tienen lectura del mouse: devuelve `nil`.

## 4. Configuración (DPI, polling, botones…)

La configuración se implementa con `ConfigurableDriver` (`Drivers/ConfigurableDriver.swift`):

```swift
extension MarcaModeloDriver: ConfigurableDriver {
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability> { [.pollingRate] }
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig? { /* … */ }
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws { /* … */ }
}
```

Una capacidad **solo se declara** cuando cumple todo esto:

1. Captura del tráfico del **driver oficial** haciendo ese cambio, adjunta en el PR.
2. Prueba en **hardware real**: el cambio se aplica y se puede revertir.
3. Mecanismo para **respaldar y restaurar** la configuración previa.

Mientras tanto, la ventana **Configurar…** muestra la capacidad como "Requiere el protocolo del fabricante".
