# Guía de contribución

¡Gracias por querer mejorar Cheddar! 🧀 Esta guía explica cómo aportar, desde reportar tu mouse hasta escribir un driver nuevo.

Al participar aceptas el [Código de conducta](CODE_OF_CONDUCT.md).

## Tabla de contenidos

- [Formas de contribuir](#formas-de-contribuir)
- [Entorno de desarrollo](#entorno-de-desarrollo)
- [Estilo de código](#estilo-de-código)
- [Commits](#commits)
- [Pull requests](#pull-requests)
- [Regla de seguridad: escritura de configuración](#regla-de-seguridad-escritura-de-configuración)
- [Capturar protocolo](#capturar-protocolo)

## Formas de contribuir

### 🖱️ Reportar un mouse nuevo

Aunque tu mouse todavía no sea compatible, tu reporte es el primer paso para agregarlo. Con el receptor conectado y el mouse encendido, ejecuta:

```sh
/Applications/Cheddar.app/Contents/MacOS/Cheddar --list
/Applications/Cheddar.app/Contents/MacOS/Cheddar --print
```

Abre un issue con la plantilla [**Mi mouse no aparece**](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) y pega ambas salidas. Indica también la marca, el modelo exacto y si existe software oficial (Windows o web).

### 🧪 Verificar un driver experimental

Los drivers 🧪 se escribieron a partir de documentación de otros proyectos. Si tienes uno de esos mouses:

1. Ejecuta `--print` con el mouse a distintos niveles de carga.
2. Compara el resultado con el software oficial o con el indicador del propio mouse.
3. Comenta en un issue de dispositivo si coincide. Con una confirmación en hardware, el driver pasa a ✅.

### 🛠️ Agregar un driver

Sigue la guía paso a paso [docs/ADDING_A_DRIVER.md](docs/ADDING_A_DRIVER.md): identificar el dispositivo, capturar el protocolo, implementar `BatteryDriver`, escribir pruebas y documentar.

### 🌍 Traducciones

Hoy la interfaz está en español. Si quieres ayudar a internacionalizarla (inglés, portugués…), abre primero un issue para acordar el enfoque (`Localizable.strings` o String Catalogs).

### 📝 Documentación

Las correcciones del README, de `docs/PROTOCOL.md` o de esta guía también son contribuciones valiosas. Para cambios chicos puedes abrir el PR directamente.

## Entorno de desarrollo

Requisitos: macOS 13 o posterior y las Xcode Command Line Tools (`xcode-select --install`). No hace falta Xcode completo ni ningún gestor de paquetes.

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make build      # compila build/Cheddar.app
make test       # pruebas de parsers y timeouts
make run        # compila y abre la app
```

| Ruta | Contenido |
|---|---|
| `Sources/Cheddar/Drivers/` | Un archivo por familia de receptores, `HIDChannel` y la arquitectura de configuración |
| `Sources/Cheddar/Core/` | Detección de dispositivos, modelos, preferencias y notificaciones |
| `Sources/Cheddar/UI/` | Ícono de la barra, tarjetas del menú, preferencias y ventana de configuración |
| `Tests/` | Pruebas sin dependencias (`make test`) |
| `scripts/` | Build, pruebas, ícono y previews |

Consejo: `--list` y `--print` permiten depurar un driver sin abrir la app.

## Estilo de código

- Sigue las [Swift API Design Guidelines](https://www.swift.org/documentation/api-design-guidelines/).
- **Sin dependencias externas**: solo frameworks del sistema (AppKit, SwiftUI, IOKit, Combine…).
- Los comentarios y textos de UI van en español; los identificadores, en inglés.
- Documenta cada driver con un comentario `///` que describa el protocolo y enlace la fuente.
- Las funciones de parseo deben ser **puras y estáticas** (`static func parse(_:)`) para poder probarlas.
- Nada de trabajo bloqueante en el hilo principal: las lecturas HID van en la cola del `DeviceManager`.
- Compila sin warnings (`make build`).

## Commits

Usamos [Conventional Commits](https://www.conventionalcommits.org/es/v1.0.0/):

```
<tipo>(<alcance opcional>): <descripción en imperativo>
```

| Tipo | Uso |
|---|---|
| `feat` | Funcionalidad nueva (p. ej. `feat(drivers): add SteelSeries Aerox 3 driver`) |
| `fix` | Corrección de bug |
| `docs` | Solo documentación |
| `refactor` | Cambio de código sin cambiar comportamiento |
| `test` | Pruebas |
| `build` / `ci` | Scripts de build, Makefile o GitHub Actions |
| `chore` | Mantenimiento |

## Pull requests

1. Haz un fork y crea una rama desde `main`: `git checkout -b feat/driver-marca-modelo`.
2. Haz tus cambios, con pruebas cuando aplique.
3. Verifica que `make build` y `make test` pasen sin warnings.
4. Actualiza el `CHANGELOG.md` (sección *Unreleased*) y la documentación.
5. Abre el PR completando la plantilla. Si tocaste un driver, incluye la salida de `--print` en hardware real.
6. Responde la revisión. Se hace squash al hacer merge.

Mantén los PR enfocados: un driver o una mejora por PR.

## Regla de seguridad: escritura de configuración

Cheddar es **de solo lectura** por defecto. Un comando mal formado puede dejar un mouse desconfigurado o, en el peor caso, inutilizable hasta reinstalar el firmware.

Por eso, **todo PR que escriba configuración al mouse** (DPI, polling rate, botones, RGB, LOD, perfiles…) requiere:

1. 📼 **Evidencia de captura del driver oficial** haciendo exactamente ese cambio (Wireshark + USBPcap en Windows, o el registro de WebHID), adjunta o enlazada en el PR.
2. 🖱️ **Prueba en hardware real**: el cambio se aplica, persiste como corresponde y se puede revertir. Indica el modelo, el firmware y el VID:PID.
3. 💾 **Respaldo y restauración**: antes de escribir, el driver lee y guarda la configuración actual, y existe una forma documentada de restaurarla.
4. Solo se declaran en `capabilities(for:)` las capacidades que cumplen los tres puntos.

Los PR que no cumplan estas condiciones no se aceptan, aunque el código se vea correcto.

## Capturar protocolo

Los ajustes de hardware (DPI por etapas, polling rate, LOD, debounce, angle snapping, ripple, motion sync, reposo, RGB, perfiles y botones en la memoria del mouse) se habilitan modelo por modelo con una captura del software oficial. En la ventana **Configurar…** cada ajuste dice si para tu modelo hay un *"protocolo documentado, sin verificar"* (otro proyecto lo describió) o si está *"sin protocolo para este modelo"*.

**Cómo capturarlo:**

1. **Driver web (WebHID), si tu marca lo tiene** (ATK HUB, Pulsar, VXE, LAMZU…): ábrelo en Chrome, abre las herramientas de desarrollo y, en la consola, registra los envíos antes de conectar el mouse:
   ```js
   const s = HIDDevice.prototype.sendReport, f = HIDDevice.prototype.sendFeatureReport;
   HIDDevice.prototype.sendReport = function (id, d) { console.log('OUT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return s.call(this, id, d); };
   HIDDevice.prototype.sendFeatureReport = function (id, d) { console.log('FEAT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return f.call(this, id, d); };
   ```
2. **Driver de Windows:** instala [Wireshark](https://www.wireshark.org/) con **USBPcap**, inicia la captura en el bus del receptor y abre el software oficial.
3. **Haz un solo cambio a la vez** y anótalo: por ejemplo, DPI 800 → 1600, después polling 1000 → 500 Hz y después vuelve a los valores originales. Haz también una **lectura** (abrir el programa sin cambiar nada), porque así se ve cómo se lee la configuración actual.
4. Abre un [issue de dispositivo](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) con el VID:PID (`--list`), el modelo, el firmware, la lista de cambios en orden y el archivo `.pcapng` o el registro de la consola.

Con eso se puede implementar el ajuste cumpliendo la [regla de seguridad](#regla-de-seguridad-escritura-de-configuración).

---

¿Dudas? Abre una [discusión](https://github.com/Wachitugo/cheddar/discussions). ¡Gracias por aportar! 🧀

## Firma estable y permisos

macOS guarda los permisos de Privacidad (*Monitoreo de entrada*, *Accesibilidad*) asociados a la **firma** de la app. Con firma *ad-hoc* (`codesign --sign -`), cada compilación tiene una firma distinta y macOS la trata como otra app: los permisos se pierden en cada versión.

Para evitarlo, Cheddar se puede firmar con un certificado **autofirmado** estable, "Cheddar Self-Signed":

- `scripts/make-signing-cert.sh` genera el certificado (`signing/`, ignorado por git) e indica cómo guardarlo como secretos de GitHub (`MACOS_CERT_P12`, `MACOS_CERT_PASSWORD`).
- La CI lo importa en un llavero temporal y firma con él cuando los secretos existen; si no, firma *ad-hoc*.
- En local, `scripts/sign.sh` (que usan `make build`, `make dist` y `make dmg`) usa la identidad de `CODESIGN_IDENTITY` o, si existe en tu llavero, "Cheddar Self-Signed". `CODESIGN_IDENTITY=-` fuerza ad-hoc.

No reemplaza a un Developer ID de Apple: Gatekeeper sigue pidiendo **Abrir** la primera vez. Solo mantiene la identidad de la app estable entre versiones.
