# Changelog

Todos los cambios relevantes de este proyecto se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y el proyecto sigue
[Semantic Versioning](https://semver.org/lang/es/).

## [Unreleased]

## [1.2.0] - 2026-12-10

### Agregado
- **Aviso de actualizaciones**: Cheddar revisa GitHub Releases al abrirse y una vez al día. Si hay una versión nueva, aparece **🎉 Actualización disponible** arriba del menú (con un puntito en el ícono de la barra) y una ventana con las novedades y los botones *Descargar*, *Más tarde* y *Omitir esta versión*. Envía una notificación por versión si las notificaciones están permitidas.
- **Buscar actualizaciones…** en el menú, y en *Preferencias → General*: opción *Buscar actualizaciones automáticamente* (activada por defecto), fecha de la última comprobación y botón *Buscar ahora*.
- Las notas de cada release de GitHub se generan desde este CHANGELOG (`scripts/changelog-section.sh`).

### Privacidad
- La única conexión a internet es una consulta a `api.github.com` para buscar actualizaciones, que se puede desactivar. No envía datos tuyos ni de tu mouse.

### Corregido
- Attack Shark X8 Plus (`1D57:FA60`, issue #1): la colección `000A` está en una interfaz cuya colección primaria es `0001:0080`; ahora se detecta, y por dispositivo gana el driver de mayor prioridad entre todas sus colecciones. La escucha filtra el report `03`.
- Receptores de teclado AULA / Compx (`3554:FA09`, y `FB40` con reports de 20 bytes) ya no se toman por mouses Compx.
- macOS crea un `IOHIDDevice` por interfaz USB y solo expone la primera colección como "primaria": los drivers que usan una colección secundaria (p. ej. Logitech `FF00:0002`) nunca coincidían. Ahora se evalúan todas las colecciones de `DeviceUsagePairs`.
- Receptor AJAZZ "2.4G 8K": el parser ahora entiende la respuesta `0xF7` por slots (teclado / mouse / dormido); se sigue rechazando el frame transitorio `05 AD 04`.

### Cambiado
- El driver AJAZZ SONiX 8K pasa a ser **RongyuanDriver** (mismo id `ajazz-sonix-8k`, se conservan las preferencias). El receptor `3151:402D` se nombra según el producto: "AJAZZ 2.4G 8K" → AJ159 Pro, "2.4G Wireless Mouse" → Attack Shark R3. Se quitó `3151:4026` (mouse con cable, sin consulta de batería).
- 🧪 **Logitech**: receptores detectados por PID (Lightspeed, Unifying, Nano, Bolt), PRO X3 (`C54F`/`C0A9`) en `FF43`, registros de batería HID++ 1.0 (`0x0D`/`0x07`) y niveles por flags de la feature `0x1004`.
- 🧪 **Razer**: también se prueba el transaction ID `0x80` (Mamba Wireless).
- README: tabla de compatibilidad con columna **Fuente**, entradas 🔜 de Corsair, MCHOSE, Rapoo y G-Wolves (protocolo antiguo), y créditos con licencias.

### Agregado
- Más modelos 🧪 (solo lectura, con frames citados en las pruebas):
  - **Compx**: tabla ampliada de Pulsar (TenZ, 4K, 8K Link), VXE MAD R / R1 SE+, ATK (X1 Ultimate, A9 Ultimate / SE / Air+, Dragonfly A9 NB Ultra, U2 Ultra), LAMZU Thorn 4K, VGN (F1, F2, Y2, UFO y la serie `391D` MasterGT / Turbo), Zaopin Z2 1K, HATOR Quasar 3 / Pulsar 3, Redragon M991 / M916 Pro / M913, Corsair Sabre v2 Pro, AJAZZ AJ199 4K / AJ179 V2, Scyrox, Cougar, Kysona, Pwnage Symm 3, CHERRY XTRFY, ENDORFY, HECATE y más; el nombre del Pulsar detrás del receptor se lee del mouse (ReadCIDMID). `3554:FB43`/`FB44` se nombra "X8 Ultra / R11 Ultra" (receptor compartido).
  - **Pulsar X2 V3 Mini** (SONiX, `3710:5403` / `3402`).
  - **Attack Shark** R5 Ultra, R6, R8 y M5 Ultra (`373E`), **Hitscan** Hyperlight y **Glorious** serie 2 (consulta Sinowealth).
  - **AJAZZ** AJ139 V2 MC (y VGN Dragonfly 3 Pro), AJ200 / AJ200P y AJ179 V2 MAX / AJ159P por cable (XCTECH, con checksum y estado del enlace).
  - **HyperX** Haste 2 Mini, Haste 2 Core, Saga Pro y Pulsefire Dart; **Ninjutso** Ten / Ten Air, Sora V2 y **Sprime** PM1; **Darmoshark** M3 PRO (con estado de carga).
  - **ASUS** ROG / TUF, **Cooler Master** MM712 / MM731, **CHERRY** MX 3.0S, **Machenike** L7 y **MSI** VERSA PRO / VERSA 300 Elite / Clutch GM31.
- `--list` muestra todas las colecciones de cada interfaz y `--list --verbose` imprime el report descriptor.
- Prueba que recorre el registro y falla si dos drivers específicos reclaman la misma colección VID:PID.
- Serie **Attack Shark X8** 🧪: X8 SE, X8 Plus y X8 Pro con receptor Xenta (`1D57:FA60`, `FA62`, `FA65`) y X8 Pro por cable (`1D57:2126`), con su nombre de modelo; X8 Ultra con receptor Compx 8K (`3554:FB44`) o cable (`3554:FB43`).
- Driver Attack Shark Xenta: más códigos de modelo (X3 Pro, X3, X1, X11 SE/Pro, G3, G3 Pro, V3, X6), frames `0x43`, el mouse conectado por cable (`FA55`, `2155`) y la colección vendor `FF00:0001` de una firmware del receptor `FA65`.
- Drivers experimentales de solo lectura, reimplementados desde las descripciones de HaloBattery (MIT) y sus fuentes:
  - 🧪 **Rongyuan / ROYUAN**: 88 receptores 2.4G (BatteryTray, MIT).
  - 🧪 **WLmouse** Beast X / X Max / X Mini Pro (`36A7`) y **G-Wolves** (`33E4`, receptor 8K y modelos de protocolo nuevo): consulta Sinowealth.
  - 🧪 **Endgame Gear** XM2we (`3367:1961`), **DAREU** A950 (`260D`), **Fantech** Helios Go XD5 y **Redragon** Invader Pro (`25A7`): feature `0x08` → input `0x09`.
  - 🧪 **VAXEE** (`3057`, feature `0x0E`), **BenQ ZOWIE** EC-CW / U2 / DW (`04A5`), **Finalmouse** UltralightX (`361D:0100`) y **Keychron** M5 / Ultra-Link 8K (`3434`).
- Pruebas de los parsers nuevos con frames citados de sus fuentes.

### Agregado
- 🧪 **Cheddar para Windows (beta)** en `windows/` (.NET 8, WinForms, sin dependencias NuGet en la app):
  - App de bandeja del sistema con ícono dinámico (mouse que se llena o porcentaje), tooltip y menú con una línea por mouse.
  - Port de **todos los drivers** de macOS (mismos VID/PID, colecciones, bytes y parsers; solo lectura) sobre SetupAPI + `hid.dll` por P/Invoke. `ReportCodec` adapta el byte de report ID que Windows antepone siempre (p. ej. AJAZZ: `00 00 00 64` → % en `buffer[3]`).
  - Batería de mouses **Bluetooth** desde la propiedad de batería que publica Windows (la de Configuración → Bluetooth), experimental.
  - Aviso de batería baja, preferencias (intervalo, umbral, ícono, drivers experimentales, mouse principal), **iniciar con Windows** (`HKCU\…\Run`).
  - **Medir DPI** y **Medir polling rate** con Raw Input (sin permisos).
  - **Aviso de actualizaciones** desde GitHub Releases (al iniciar y cada 24 h; Descargar / Más tarde / Omitir esta versión).
  - Modo terminal en el mismo `Cheddar.exe`: `--print`, `--list`, `--measure-dpi`, `--measure-polling`, `--version` (un solo exe; zip < 60 MB).
  - Pruebas xUnit (parsers, conversión de reports, medición y versiones) y workflow `windows.yml` que publica `Cheddar-Windows.zip` (x64) y `Cheddar-Windows-arm64.zip`.
- Guía para testers de Windows con captura de protocolo por Wireshark + USBPcap (`docs/WINDOWS-BETA-TESTING.md`) y plantilla de issue *Prueba de la beta de Windows*.

## [1.1.0] - 2026-12-10

### Agregado
- Drivers experimentales (solo lectura de batería):
  - 🧪 **SteelSeries** (`1038`): Aerox 3/5/9 Wireless y Prime (Mini) Wireless (comando `0x92`/`0xD2`), Rival 3 Wireless (Gen 1 y 2) y Rival 650 Wireless (comando `AA 01`).
  - 🧪 **HyperX** (`03F0`): Pulsefire Haste Wireless (heartbeat `0x51`) y Pulsefire Haste 2 Wireless (protocolo NGENUITY `50 02`).
  - 🧪 **Glorious** Model O/O-/D/D- Wireless (`258A`) y **LAMZU Maya X** (`373E`): consulta Sinowealth por feature report.
  - 🧪 **Receptores Compx** (report `0x08`, comando `0x04`): Pulsar, VXE / ATK, LAMZU Atlantis, VGN Dragonfly, Zaopin Z2, Teevolution Terra Pro y un driver genérico para otros receptores `3554`/`373B`/`3710`.
  - 🧪 **Ninjutso** Sora V3 (`093A`) y **Darmoshark** con receptor Nordic (`1915`).
- Pruebas de los parsers nuevos con frames citados de sus fuentes.
- **Medir DPI** (⌘D en el menú y en *Configurar… → Rendimiento*): mide el DPI real a partir de las cuentas crudas del sensor y una distancia conocida (5/10/15 cm o 2/4/6 in), con promedio de varias mediciones. Pide *Monitoreo de entrada* solo al usarla. Se guarda el último DPI medido por mouse.
- Opción de terminal `--measure-dpi [cm]`.
- **Ajustes por software** para cualquier mouse (Preferencias → Mouse y pestaña *Ajustes de Cheddar* en *Configurar…*), con **Restablecer valores del sistema**:
  - **Medir polling rate** (promedio, máximo y frecuencia estándar más cercana).
  - **Desactivar aceleración**, curva de aceleración y sensibilidad del puntero (IOKit `IOHIDServiceClientSetProperty`, sin permisos). Se restauran al salir.
  - **Botones 3, 4 y 5**: Atrás, Adelante, Mission Control, Mostrar escritorio, Launchpad, Cambiar de app, atajo personalizado o Desactivar (requiere Accesibilidad).
  - **Scroll**: invertir solo en el mouse, velocidad y scroll lineal (requiere Accesibilidad).
- Guía [Capturar protocolo](CONTRIBUTING.md#capturar-protocolo).
- **Instalador DMG** (`make dmg`): `Cheddar.dmg` con fondo, flecha y acceso directo a Aplicaciones. Botón **Descargar para macOS** en el README.
- Los releases publican `Cheddar.dmg` y `Cheddar-macOS.zip` con **nombres estables**, así el enlace `releases/latest/download/…` siempre apunta a la última versión.

### Cambiado
- *Configurar…*: los ajustes de hardware ya no dicen solo "Próximamente". Ahora indican si el protocolo está documentado o falta, enlazan a cómo ayudar y muestran el DPI y el polling medidos con un botón **Medir**.
- Preferencias organizadas en pestañas (*General* y *Mouse*).
- El zip del release pasa a llamarse `Cheddar-macOS.zip` (antes `Cheddar-x.y.z.zip`).
- La sección de instalación del README ahora prioriza el DMG; compilar desde el código queda como opción para desarrolladores.

## [1.0.0] - 2026-12-10

### Agregado
- App de barra de menú con el porcentaje de batería de mouses gaming, con ícono propio (un mouse que se llena según la carga).
- Arquitectura de drivers multimarca (`BatteryDriver`, `DriverRegistry`) con detección en caliente (`DeviceManager`).
- Drivers:
  - ✅ AJAZZ "2.4G 8K" (`3151`), verificado con el AJ159 Pro (`3151:402D`).
  - ✅ Batería nativa de macOS para mouses Bluetooth (`BatteryPercent`).
  - 🧪 AJAZZ Compx (`248A`), AJAZZ XCTECH (`249A`), Attack Shark Xenta (`1D57`), Logitech HID++ 2.0 (`046D`) y Razer (`1532`).
- Menú con una tarjeta por mouse, insignia "Experimental" y estado vacío con enlace para reportar dispositivos.
- Preferencias: dispositivos, mouse principal, drivers experimentales, intervalo, estilo de ícono, porcentaje, umbral, notificaciones e inicio de sesión.
- Notificación de batería baja (una por mouse, se re-arma al recuperarse).
- Arquitectura de configuración (`ConfigurableDriver`, `MouseConfig`, `ConfigChange`) y ventana **Configurar…** por dispositivo, deshabilitada hasta verificar protocolos.
- Modo terminal: `--print`, `--list` y `--help`.
- Pruebas de parsers y timeouts (`make test`), previews generadas (`make previews`), CI en GitHub Actions y documentación de protocolos.

[Unreleased]: https://github.com/Wachitugo/cheddar/compare/v1.2.0...HEAD
[1.2.0]: https://github.com/Wachitugo/cheddar/compare/v1.1.0...v1.2.0
[1.1.0]: https://github.com/Wachitugo/cheddar/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/Wachitugo/cheddar/releases/tag/v1.0.0
