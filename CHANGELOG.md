# Changelog

Todos los cambios relevantes de este proyecto se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y el proyecto sigue
[Semantic Versioning](https://semver.org/lang/es/).

## [Unreleased]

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

[Unreleased]: https://github.com/Wachitugo/cheddar/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/Wachitugo/cheddar/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/Wachitugo/cheddar/releases/tag/v1.0.0
