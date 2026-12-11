[English](CONTRIBUTING.md) | **Español** | [Português](CONTRIBUTING.pt-BR.md) | [简体中文](CONTRIBUTING.zh-CN.md)

# Guía de contribución

¡Gracias por querer mejorar Cheddar! 🧀 Esta guía explica cómo aportar, desde reportar tu mouse hasta escribir un driver nuevo.

Al participar aceptas el [Código de conducta](CODE_OF_CONDUCT.es.md).

## Tabla de contenidos

- [Formas de contribuir](#formas-de-contribuir)
- [Entorno de desarrollo](#entorno-de-desarrollo)
- [Estilo de código](#estilo-de-código)
- [Traducciones](#traducciones)
- [Commits](#commits)
- [Pull requests](#pull-requests)
- [Regla de seguridad: escritura de configuración](#regla-de-seguridad-escritura-de-configuración)
- [Capturar protocolo](#capturar-protocolo)
- [Firma estable y permisos](#firma-estable-y-permisos)

## Formas de contribuir

### 🖱️ Reportar un mouse nuevo

Aunque tu mouse todavía no sea compatible, tu reporte es el primer paso para agregarlo. Con el receptor conectado y el mouse encendido, ejecuta:

```sh
/Applications/Cheddar.app/Contents/MacOS/Cheddar --list
/Applications/Cheddar.app/Contents/MacOS/Cheddar --print
```

Abre un issue con la plantilla [**Mi mouse no aparece**](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) y pega ambas salidas. Indica también la marca, el modelo exacto y si existe software oficial (Windows o web). En Windows usa `Cheddar.exe --list | more` y el [formulario de la beta de Windows](https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml).

### 🧪 Verificar un driver experimental

Los drivers 🧪 se escribieron a partir de documentación de otros proyectos. Si tienes uno de esos mouses:

1. Ejecuta `--print` con el mouse a distintos niveles de carga.
2. Compara el resultado con el software oficial o con el indicador del propio mouse.
3. Comenta en un issue de dispositivo si coincide. Con una confirmación en hardware, el driver pasa a ✅.

### 🛠️ Agregar un driver

Sigue la guía paso a paso [docs/ADDING_A_DRIVER.es.md](docs/ADDING_A_DRIVER.es.md): identificar el dispositivo, capturar el protocolo, implementar `BatteryDriver`, escribir pruebas y documentar.

### 🌍 Traducciones

La app y la documentación están en inglés, español, portugués (Brasil) y chino simplificado. Las correcciones y los idiomas nuevos son muy bienvenidos: mira [Traducciones](#traducciones).

### 📝 Documentación

Las correcciones del README, de `docs/PROTOCOL.md` o de esta guía también son contribuciones valiosas. Para cambios chicos puedes abrir el PR directamente.

## Entorno de desarrollo

Requisitos: macOS 13 o posterior y las Xcode Command Line Tools (`xcode-select --install`). No hace falta Xcode completo ni ningún gestor de paquetes.

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make build      # compila build/Cheddar.app
make test       # pruebas de parsers y timeouts + verificación de traducciones
make run        # compila y abre la app
```

| Ruta | Contenido |
|---|---|
| `Sources/Cheddar/Drivers/` | Un archivo por familia de receptores, `HIDChannel` y la arquitectura de configuración |
| `Sources/Cheddar/Core/` | Detección de dispositivos, modelos, preferencias, notificaciones y localización |
| `Sources/Cheddar/UI/` | Ícono de la barra, tarjetas del menú, preferencias y ventana de configuración |
| `Resources/<idioma>.lproj/` | `Localizable.strings` de cada idioma |
| `Tests/` | Pruebas sin dependencias (`make test`) |
| `scripts/` | Build, firma, pruebas, verificación de traducciones y enlaces, ícono, previews y notas de release |
| `windows/` | Beta de Windows (.NET 8); mira [windows/README.md](windows/README.md) |

Consejo: `--list` y `--print` permiten depurar un driver sin abrir la app.

## Estilo de código

- Sigue las [Swift API Design Guidelines](https://www.swift.org/documentation/api-design-guidelines/).
- **Sin dependencias externas**: solo frameworks del sistema (AppKit, SwiftUI, IOKit, Combine…).
- Los identificadores y los comentarios nuevos van en inglés. Todo texto de UI pasa por `L("English text")` (ver [Traducciones](#traducciones)); nunca pongas un literal visible directamente en una vista.
- La salida del modo terminal (`--print`, `--list`…) se mantiene en inglés y **no** se traduce, para que los reportes de los issues sean iguales para todos.
- Documenta cada driver con un comentario `///` que describa el protocolo y enlace la fuente.
- Las funciones de parseo deben ser **puras y estáticas** (`static func parse(_:)`) para poder probarlas.
- Nada de trabajo bloqueante en el hilo principal: las lecturas HID van en la cola del `DeviceManager`.
- Compila sin warnings (`make build`).

## Traducciones

El idioma fuente es el **inglés**: la clave es el propio texto en inglés, así que si falta una traducción se muestra el inglés.

| Plataforma | Archivos | Cómo se usa |
|---|---|---|
| macOS | `Resources/{en,es,pt-BR,zh-Hans}.lproj/Localizable.strings` | `L("Measure DPI")`, `L("Configure %@", name)`; los argumentos siempre son `%@` (formatea los números antes) y un signo de porcentaje literal en una clave con formato se escribe `%%` |
| Windows | `windows/Cheddar.Windows/Strings.resx` + `Strings.{es,pt-BR,zh-Hans}.resx` | `L.T("Measure DPI")`, `L.T("Last checked: {0}", date)` |
| Docs | `README.md`, `README.es.md`, `README.pt-BR.md`, `README.zh-CN.md` (mismo esquema en `CONTRIBUTING` y `docs/`) | El inglés es la versión principal; mantén el selector de idioma arriba en cada archivo |

Al agregar o cambiar un texto de UI:

1. Escribe el texto en inglés en el código con `L(…)` / `L.T(…)`.
2. Agrega la clave en **todos** los archivos de idioma (si no puedes traducirla, usa el texto en inglés; otra persona la traducirá).
3. Ejecuta `make test`: `scripts/check-localization.sh` falla si falta una clave en algún idioma, si los placeholders no coinciden o si encuentra literales que no pasan por `L()`.
4. Comprueba que las traducciones largas (el portugués suele ser la más larga) quepan: la tarjeta del menú mide unos 270 pt de ancho.

Para agregar un **idioma nuevo**, crea `Resources/<código>.lproj/Localizable.strings` con todas las claves, agrega el código a `CFBundleLocalizations` en `Resources/Info.plist` y a `AppLanguage` en `Sources/Cheddar/Core/Localization.swift`, agrega `Strings.<código>.resx` y la entrada de `SatelliteResourceLanguages` en Windows, y súmalo a `LANGS` en `scripts/check-localization.sh`.

Usa un lenguaje natural y técnico: mantén términos como DPI, polling rate, HID, report, LOD y 2.4 GHz, y traduce "receiver" como receptor.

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
2. **Driver de Windows:** instala [Wireshark](https://www.wireshark.org/) con **USBPcap**, inicia la captura en el bus del receptor y abre el software oficial. La [guía para testers de Windows](docs/WINDOWS-BETA-TESTING.es.md#5-opcional-avanzado-capturar-el-protocolo-con-wireshark--usbpcap) tiene los pasos detallados.
3. **Haz un solo cambio a la vez** y anótalo: por ejemplo, DPI 800 → 1600, después polling 1000 → 500 Hz y después vuelve a los valores originales. Haz también una **lectura** (abrir el programa sin cambiar nada), porque así se ve cómo se lee la configuración actual.
4. Abre un [issue de dispositivo](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) con el VID:PID (`--list`), el modelo, el firmware, la lista de cambios en orden y el archivo `.pcapng` o el registro de la consola.

Con eso se puede implementar el ajuste cumpliendo la [regla de seguridad](#regla-de-seguridad-escritura-de-configuración).

## Firma estable y permisos

macOS guarda los permisos de Privacidad (*Monitoreo de entrada*, *Accesibilidad*) asociados a la **firma** de la app. Con firma *ad-hoc* (`codesign --sign -`), cada compilación tiene una firma distinta y macOS la trata como otra app: los permisos se pierden en cada versión.

Para evitarlo, Cheddar se puede firmar con un certificado **autofirmado** estable, "Cheddar Self-Signed":

- `scripts/make-signing-cert.sh` genera el certificado (`signing/`, ignorado por git) e indica cómo guardarlo como secretos de GitHub (`MACOS_CERT_P12`, `MACOS_CERT_PASSWORD`).
- La CI lo importa en un llavero temporal y firma con él cuando los secretos existen; si no, firma *ad-hoc*.
- En local, `scripts/sign.sh` (que usan `make build`, `make dist` y `make dmg`) usa la identidad de `CODESIGN_IDENTITY` o, si existe en tu llavero, "Cheddar Self-Signed". `CODESIGN_IDENTITY=-` fuerza ad-hoc.

No reemplaza a un Developer ID de Apple: Gatekeeper sigue pidiendo **Abrir** la primera vez. Solo mantiene la identidad de la app estable entre versiones.

---

¿Dudas? Abre una [discusión](https://github.com/Wachitugo/cheddar/discussions). ¡Gracias por aportar! 🧀
