# Cheddar para Windows (beta)

App de bandeja del sistema que muestra la batería de tu mouse gaming junto al reloj de Windows. Es el port de [Cheddar para macOS](../README.es.md): mismos drivers, mismas reglas (**solo lectura**) y la misma documentación de protocolos ([`docs/PROTOCOL.md`](../docs/PROTOCOL.md)).

> **Beta sin probar en hardware.** Todo el código se compiló y se probó con tests unitarios en GitHub Actions, pero nadie del proyecto lo ha ejecutado todavía con un mouse real en Windows. Si lo pruebas, sigue la [guía para testers](../docs/WINDOWS-BETA-TESTING.es.md) ([English](../docs/WINDOWS-BETA-TESTING.md)).

## Descargar

| Equipo | Instalador (recomendado) | Portable |
|---|---|---|
| Windows 10/11 (Intel/AMD, lo más común) | [`Cheddar-Setup.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup.exe) | [`Cheddar-Windows.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows.zip) |
| Windows 11 en ARM (Snapdragon) | [`Cheddar-Setup-arm64.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup-arm64.exe) | [`Cheddar-Windows-arm64.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows-arm64.zip) |

Desde la v1.2.0 se publican en el mismo release que la versión de macOS. Las compilaciones intermedias están en la pestaña **Actions** → ejecución "Windows (beta)" más reciente → *Artifacts* (requiere iniciar sesión en GitHub).

**Instalador:**
1. Abre `Cheddar-Setup.exe`. Si aparece **"Windows protegió su PC"** (SmartScreen), haz clic en **Más información → Ejecutar de todas formas**. Pasa porque la app no tiene una firma de pago, no porque sea peligrosa.
2. Sigue el asistente (English, Español, Português, 简体中文). Instala solo para tu usuario en `%LOCALAPPDATA%\Programs\Cheddar`, sin permisos de administrador; agrega Cheddar al menú Inicio y, opcionalmente, un acceso en el escritorio y el inicio con Windows.
3. Para actualizar, ejecuta el instalador nuevo (cierra Cheddar y conserva tus preferencias). Para desinstalar: **Configuración → Aplicaciones → Aplicaciones instaladas → Cheddar**.

**Portable:** descomprime el zip en una carpeta (por ejemplo `Documentos\Cheddar`) y abre `Cheddar.exe`.

El instalador se genera con [Inno Setup](https://jrsoftware.org/isinfo.php) desde [`installer/Cheddar.iss`](installer/Cheddar.iss).

No necesita instalar .NET, ni permisos de administrador, ni drivers del fabricante.

## Funciones

- 🖱️ Ícono en la bandeja con un mouse que se llena según la batería (o el número, si lo prefieres). Se pone **rojo** con batería baja.
- 📋 Menú (clic izquierdo o derecho) con una línea por mouse: nombre, %, si está cargando, en reposo o es **Experimental**. Clic en un mouse = mostrarlo en el ícono.
- 🔔 Aviso de batería baja con umbral configurable (una notificación por mouse).
- ⚙️ Preferencias: intervalo de lectura, umbral, iniciar con Windows, drivers experimentales, mouse principal e **idioma** (English, Español, Português, 简体中文; por defecto, el de Windows).
- 📏 **Medir DPI** y **Medir polling rate** con Raw Input (no necesitan permisos).
- 🎉 Aviso de actualizaciones desde GitHub Releases (una vez al día, desactivable).
- ⌨️ Modo terminal en el mismo `Cheddar.exe` para diagnóstico (su salida siempre está en inglés, para que los reportes sean iguales para todos).

## Modo terminal

El mismo `Cheddar.exe` funciona en la terminal cuando le pasas una opción (un solo exe para que el zip sea pequeño). Abre una terminal en la carpeta (clic derecho → *Abrir en Terminal*) y ejecuta:

```powershell
.\Cheddar.exe --print | Out-Host            # batería de todos los mouses compatibles
.\Cheddar.exe --list | Out-Host             # todas las colecciones HID (para reportar mouses nuevos)
.\Cheddar.exe --measure-dpi 10              # medir DPI deslizando el mouse 10 cm (abre su propia ventana)
.\Cheddar.exe --measure-polling             # medir polling rate (abre su propia ventana)
.\Cheddar.exe --help | Out-Host
```

En `cmd` usa `Cheddar.exe --print | more` (o `start /wait Cheddar.exe --print`).

> **¿Por qué `| Out-Host` / `| more`?** `Cheddar.exe` es una app de ventanas, y la terminal no espera a ese tipo de apps: sin la tubería el prompt puede aparecer antes que la salida. Con la tubería la terminal espera y la salida queda limpia (también sirve `> salida.txt`). Si haces doble clic en un acceso directo con `--print`, se abre una consola propia que espera Enter antes de cerrarse.

## Compatibilidad

Los mismos drivers que macOS (tabla completa en el [README principal](../README.es.md#compatibilidad)). En Windows, **todos están sin probar**, incluido el AJAZZ que en macOS está verificado.

| Driver | Estado en Windows |
|---|---|
| AJAZZ receptor 2.4G 8K (`3151:402D` …) | 🧪 verificado en macOS, sin probar en Windows |
| AJAZZ Compx / XCTECH, Attack Shark, Logitech, Razer, SteelSeries, HyperX, Glorious, LAMZU, Pulsar, VXE/ATK, VGN, Zaopin, Teevolution, Ninjutso, Darmoshark | 🧪 experimental |
| Bluetooth (propiedad de batería de Windows) | 🧪 experimental |

## Diferencias técnicas con macOS

- **Report ID:** en Windows los buffers de `HidD_SetFeature`/`HidD_GetFeature`/`WriteFile`/`ReadFile` siempre empiezan por el report ID (`0x00` si el dispositivo no usa IDs) y miden exactamente lo que dice `HidP_GetCaps`. `ReportCodec` convierte al formato de los drivers para que los parsers sean idénticos a los de macOS. Ejemplo AJAZZ: Windows devuelve `00 00 00 64 …` (el % en `buffer[3]`); sin el ID queda `00 00 64 …` y el parser lee `frame[2]`.
- **Colecciones de mouse:** Windows abre en exclusiva las colecciones de mouse/teclado; Cheddar las abre sin acceso, lo que permite feature reports (Razer) pero no input/output reports.
- **Bluetooth:** el equivalente de la propiedad `BatteryPercent` de macOS es `DEVPKEY_Bluetooth_Battery`, el % que Windows obtiene del servicio GATT Battery (`0x180F`) y muestra en Configuración → Bluetooth. Se lee con `CM_Get_DevNode_Property` (cfgmgr32), sin WinRT: la proyección de WinRT añadía ~25 MB al exe.
- **Sin ajustes por software** (botones, scroll, aceleración) todavía: están en el roadmap.

## Compilar

Requiere el SDK de .NET 8 en Windows:

```powershell
cd windows
dotnet test Cheddar.Windows.Tests
dotnet publish Cheddar.Windows -c Release -r win-x64 -o ..\dist\win-x64
```

| Proyecto | Qué es |
|---|---|
| `Cheddar.Core` | HID (SetupAPI + hid.dll + cfgmgr32 por P/Invoke, sin NuGet), drivers, Raw Input, actualizaciones |
| `Cheddar.Windows` | App de bandeja (WinForms) y modo terminal → `Cheddar.exe` |
| `Cheddar.Windows.Tests` | Pruebas xUnit de parsers, conversión de reports, medición y versiones |

El ícono `Assets/Cheddar.ico` y las imágenes del instalador (`installer/art`) se generan desde el mismo dibujo que usa la app (`Cheddar.Windows/UI/CheddarArt.cs`) con `dotnet run --project windows/tools/Artwork -- windows`, desde la raíz del repo.

## Roadmap de Windows

- [ ] Probar cada driver en hardware real (¡ayuda bienvenida!).
- [ ] Botones y scroll por software con un hook de bajo nivel (`WH_MOUSE_LL`).
- [ ] Instalador (MSIX o Inno Setup) y firma de código.
- [ ] Notificaciones toast nativas con botones.
