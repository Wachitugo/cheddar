# Changelog

Todos los cambios relevantes de este proyecto se documentan en este archivo.

El formato se basa en [Keep a Changelog](https://keepachangelog.com/es-ES/1.1.0/) y el proyecto sigue
[Semantic Versioning](https://semver.org/lang/es/).

## [Unreleased]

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

[Unreleased]: https://github.com/Wachitugo/cheddar/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/Wachitugo/cheddar/releases/tag/v1.0.0
