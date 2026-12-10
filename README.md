<div align="center">

<img src="docs/images/app-icon.png" width="128" alt="Ícono de Cheddar">

# Cheddar

**La batería y configuración de tu mouse gaming, en la barra de menú de macOS.**

Multimarca, nativa y sin drivers del fabricante.

[![macOS 13+](https://img.shields.io/badge/macOS-13%2B-000000?logo=apple&logoColor=white)](#requisitos)
[![Swift](https://img.shields.io/badge/Swift-5.9%2B-F05138?logo=swift&logoColor=white)](https://swift.org)
[![Licencia: MIT](https://img.shields.io/badge/licencia-MIT-blue)](LICENSE)
[![Sin dependencias](https://img.shields.io/badge/dependencias-0-brightgreen)](#cómo-funciona)
[![Build](https://github.com/Wachitugo/cheddar/actions/workflows/build.yml/badge.svg)](https://github.com/Wachitugo/cheddar/actions/workflows/build.yml)

<img src="docs/images/menu-preview.png" width="420" alt="Menú de Cheddar con varios mouses">

<sub>Vista generada con <code>make previews</code> usando datos de ejemplo.</sub>

</div>

---

Los fabricantes de mouses gaming (AJAZZ, Attack Shark, Razer…) casi nunca publican su software para Mac, y macOS no muestra la batería de los mouses con receptor 2.4 GHz. **Cheddar** 🧀 habla directamente con el receptor por HID y te muestra el porcentaje en la barra de menú, sin instalar drivers ni procesos en segundo plano del fabricante.

## Tabla de contenidos

- [Características](#características)
- [Compatibilidad](#compatibilidad)
- [Instalación](#instalación)
- [Uso](#uso)
- [Preferencias](#preferencias)
- [Uso por terminal](#uso-por-terminal)
- [Configuración del mouse (en desarrollo)](#configuración-del-mouse-en-desarrollo)
- [Cómo funciona](#cómo-funciona)
- [Solución de problemas](#solución-de-problemas)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Roadmap](#roadmap)
- [Contribuir](#contribuir)
- [Créditos](#créditos)
- [💖 Apoya el proyecto](#-apoya-el-proyecto)
- [Licencia](#licencia)

## Características

- 🖱️ **Multimarca**: un driver por familia de receptor (AJAZZ, Attack Shark, Logitech, Razer y mouses Bluetooth).
- 📊 **Varios mouses a la vez**: una tarjeta por dispositivo con nivel, estado de carga y hora de la última lectura.
- 🎯 **Ícono propio en la barra**: un mouse que se llena según la carga, para que no se confunda con la batería de tu Mac. Se pone rojo cuando queda poca.
- 🔔 **Aviso de batería baja** con umbral configurable (una notificación por mouse, sin spam).
- 🔌 **Conexión en caliente**: detecta al instante cuando conectas o desconectas un receptor.
- 😴 **Mouse en reposo**: conserva la última lectura y la muestra atenuada.
- 🔒 **Solo lectura y sin permisos especiales**: no pide *Monitoreo de entrada* ni contraseña de administrador, y no se conecta a internet.
- 🪶 **Liviana**: Swift nativo (AppKit + SwiftUI), binario universal (Apple Silicon + Intel) y cero dependencias.
- ⌨️ **Modo terminal** (`--print`, `--list`) para diagnosticar y reportar mouses nuevos.
- ⚙️ **Lista para configurar mouses**: la arquitectura para DPI, polling rate y botones ya está, y se irá habilitando por modelo a medida que se verifiquen los protocolos.

<p align="center"><img src="docs/images/statusbar-preview.png" width="420" alt="Estilos del ícono en la barra de menú"></p>

## Compatibilidad

| Estado | Significado |
|:--:|---|
| ✅ | **Verificado**: probado en hardware real |
| 🧪 | **Experimental**: implementado a partir de documentación de otros proyectos, sin probar en hardware. [¡Ayúdanos a verificarlo!](#ayuda-a-verificar-tu-mouse) |
| 🔜 | **Planificado**: buscamos contribuciones |

| Marca | Modelos / receptor | VID:PID | Estado |
|---|---|---|:--:|
| **AJAZZ** | AJ159 Pro con receptor "AJAZZ 2.4G 8K" | `3151:402D` | ✅ |
| AJAZZ | Otros receptores "2.4G 8K" SONiX (AJ159 APEX, AJ199…) | `3151:5007`, `3151:4026`, `3151:4027`, `3151:5008` | 🧪 mismo protocolo, sin probar |
| AJAZZ | AJ159 con receptor Compx (inalámbrico / cable) | `248A:5B2F`, `248A:5B2E` | 🧪 |
| AJAZZ | AJ159P / AJ159 Pro con receptor XCTECH | `249A:5C2F` | 🧪 |
| **Attack Shark** | X11, X3, X6, R1, V3 Pro, V6 (receptor Xenta) | `1D57:FA60`, `1D57:FA65` | 🧪 |
| **Logitech** | Receptores Unifying, Bolt y Lightspeed; mouses HID++ 2.0 | `046D:*` | 🧪 |
| **Razer** | Mouses inalámbricos con el protocolo de 90 bytes | `1532:*` | 🧪 |
| **Bluetooth** | Magic Mouse y mouses que macOS ya reconoce (`BatteryPercent`) | — | ✅ mecanismo nativo de macOS |
| SteelSeries, HyperX, Glorious, Pulsar, Lamzu, VXE… | — | — | 🔜 |

> [!NOTE]
> Los drivers experimentales vienen activados. Si alguno te da problemas, puedes desactivarlos en **Preferencias → Dispositivos**.

### Ayuda a verificar tu mouse

¿Tienes uno de los mouses 🧪? Ejecuta `--print` (ver [Uso por terminal](#uso-por-terminal)) y abre un [issue de dispositivo](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.md) con el resultado. Si la lectura coincide con la del software oficial, el driver pasa a ✅.

## Instalación

### Requisitos

- macOS 13 Ventura o posterior
- Mac con Apple Silicon o Intel

### Opción 1: descargar la app

1. Descarga `Cheddar-x.y.z.zip` desde [Releases](https://github.com/Wachitugo/cheddar/releases).
2. Descomprímelo y mueve **Cheddar.app** a **Aplicaciones**.
3. La app está firmada ad-hoc (no por un desarrollador registrado en Apple), así que la primera vez Gatekeeper la bloqueará. Para permitirla:

   ```sh
   xattr -dr com.apple.quarantine /Applications/Cheddar.app
   ```

   O haz clic derecho en la app → **Abrir** → **Abrir**.

### Opción 2: compilar desde el código

Necesitas las Xcode Command Line Tools (`xcode-select --install`). No hace falta Xcode completo.

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make install      # compila, copia a /Applications y la abre
```

| Comando | Qué hace |
|---|---|
| `make build` | Compila `build/Cheddar.app` (universal) |
| `make run` | Compila y abre la app |
| `make test` | Ejecuta las pruebas de los drivers |
| `make install` / `make uninstall` | Instala en `/Applications` o la quita junto con sus preferencias |
| `make dist` | Genera el zip para publicar en Releases |
| `make icon` / `make previews` | Regenera el ícono y las imágenes del README |

## Uso

Abre la app: aparece un mouse con el porcentaje en la barra de menú. Al hacer clic se despliega un menú con:

- **Una tarjeta por mouse**, con su nivel, si está cargando y cuándo se leyó. El enlace **Configurar…** abre la ventana de configuración del dispositivo.
- **Actualizar ahora** (⌘R).
- **Preferencias…** (⌘,).
- **Salir** (⌘Q).

La batería se lee al abrir la app, al abrir el menú, al despertar la Mac y cada intervalo que elijas.

## Preferencias

| Sección | Opción |
|---|---|
| **Dispositivos** | Lista de mouses detectados (marca, VID:PID, driver, estado), mouse que se muestra en la barra (automático = el de menor batería) y drivers experimentales activados o no |
| **General** | Abrir al iniciar sesión e intervalo de actualización (30 s, 1, 2 o 5 min) |
| **Barra de menú** | Estilo del ícono (mouse con nivel, símbolo del sistema o solo texto) y mostrar u ocultar el porcentaje |
| **Batería baja** | Umbral (5–50 %) y notificación. Se usa rojo por debajo del umbral y naranja por debajo del doble |

## Uso por terminal

```sh
APP=/Applications/Cheddar.app/Contents/MacOS/Cheddar

$APP --print   # lee la batería de todos los mouses compatibles
# [Verificado] AJAZZ AJ159 Pro (AJAZZ, 3151:402D): 100%

$APP --list    # lista todas las colecciones HID (para reportar mouses nuevos)
# VID:PID    Página:Uso  Transporte  Driver                 Producto
# 3151:402D  FFFF:0002   USB         ajazz-sonix-8k         AJAZZ 2.4G 8K
```

## Configuración del mouse (en desarrollo)

Cheddar ya tiene la arquitectura para **configurar** los mouses, no solo para leer la batería: el protocolo `ConfigurableDriver`, el modelo `MouseConfig` y la ventana **Configurar…** por dispositivo, con las pestañas *Rendimiento*, *Botones*, *Iluminación* y *Energía*. Esto es lo que se podrá configurar:

| Pestaña | Ajustes |
|---|---|
| **Rendimiento** | Niveles de DPI (etapas y etapa activa), polling rate, distancia de levantamiento (LOD), angle snapping, ripple control, motion sync |
| **Botones** | Reasignación de botones, macros, debounce, perfiles |
| **Iluminación** | RGB: efecto, color, brillo y velocidad |
| **Energía** | Tiempo de reposo |

> [!WARNING]
> **Todavía no hay ningún modelo con configuración habilitada.** La ventana muestra cada ajuste como *"Próximamente para este modelo"*.

¿Por qué? El **AJ159 Pro con receptor `3151:402D` no responde al protocolo de configuración documentado** para otros modelos AJAZZ (solo responde a la consulta de batería). Enviar comandos sin verificar puede dejar el mouse desconfigurado. Para habilitarlo se necesita una **captura USB del driver oficial** haciendo cada cambio (Wireshark + USBPcap en Windows). Si puedes hacerla, mira cómo en la [guía de contribución](CONTRIBUTING.md#regla-de-seguridad-escritura-de-configuración) y en [docs/ADDING_A_DRIVER.md](docs/ADDING_A_DRIVER.md#2-descubre-el-protocolo).

## Cómo funciona

1. Un `IOHIDManager` enumera los dispositivos HID **sin abrirlos**, por eso no hace falta el permiso de *Monitoreo de entrada*, y avisa cuando se conectan o desconectan.
2. Cada colección se compara con los drivers registrados (`DriverRegistry`). El primero que la reconoce se encarga de ella, y las colecciones del mismo receptor se agrupan para no duplicar el mouse.
3. El driver abre **solo** la colección que necesita (normalmente una interfaz *vendor*) y hace una **consulta de estado**: un feature report, un output report con respuesta o la escucha pasiva de los reports que el receptor ya envía.
4. Las lecturas se hacen en una cola en segundo plano con timeouts cortos, así que un mouse dormido nunca bloquea la app.

En [docs/PROTOCOL.md](docs/PROTOCOL.md) está el protocolo de cada familia de receptores, con ejemplos de frames reales.

## Solución de problemas

<details>
<summary><b>La barra muestra <code>--</code></b></summary>

- Comprueba que el receptor esté conectado y el mouse encendido. Mueve el mouse para despertarlo y pulsa **Actualizar ahora**.
- Ejecuta `--list`. Si tu receptor aparece pero sin driver (`-`), tu mouse todavía no es compatible: [repórtalo](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.md).
- Si es un driver 🧪, revisa que **Usar drivers experimentales** esté activado.
</details>

<details>
<summary><b>El número se ve atenuado</b></summary>

El mouse está en reposo o apagado y la app muestra la última lectura que conoce. Vuelve a la normalidad apenas el mouse responda.
</details>

<details>
<summary><b>macOS dice que la app "no se puede abrir" o "está dañada"</b></summary>

Es Gatekeeper, porque la app no está notarizada por Apple. Ejecuta `xattr -dr com.apple.quarantine /Applications/Cheddar.app` o ábrela con clic derecho → **Abrir**.
</details>

<details>
<summary><b>"Abrir al iniciar sesión" no funciona</b></summary>

Mueve la app a `/Applications` antes de activarlo. Si la mueves después, desactívalo y vuelve a activarlo. También puedes revisarlo en **Ajustes del Sistema → General → Ítems de inicio**.
</details>

<details>
<summary><b>El porcentaje no coincide con el del software oficial</b></summary>

Algunos receptores informan la carga en pasos (de 10 % o 25 %) o la congelan mientras el mouse está cargando. Si la diferencia es grande, abre un [bug](https://github.com/Wachitugo/cheddar/issues/new?template=bug_report.md) con la salida de `--print`.
</details>

## Estructura del proyecto

```
cheddar/
├── Sources/Cheddar/
│   ├── App.swift                  # punto de entrada y modo terminal (--print, --list)
│   ├── AppDelegate.swift          # ítem de la barra, menú, timer y ventanas
│   ├── Core/
│   │   ├── DeviceManager.swift    # detección en caliente y lecturas en segundo plano
│   │   ├── Models.swift           # HIDDeviceInfo, DetectedMouse, BatteryReading…
│   │   ├── Settings.swift         # preferencias (UserDefaults)
│   │   └── Notifier.swift         # avisos de batería baja
│   ├── Drivers/
│   │   ├── BatteryDriver.swift    # protocolo + registro de drivers
│   │   ├── ConfigurableDriver.swift # arquitectura para configurar mouses (DPI, polling…)
│   │   ├── HIDChannel.swift       # E/S HID síncrona con timeouts
│   │   ├── AjazzSonix8KDriver.swift  AjazzCompxDriver.swift  AjazzXctechDriver.swift
│   │   ├── AttackSharkDriver.swift   LogitechHIDPPDriver.swift  RazerDriver.swift
│   │   └── GenericHIDBatteryDriver.swift
│   └── UI/                        # ícono de la barra, tarjetas, preferencias y configuración
├── Tests/DriverTests.swift        # pruebas de parsers y timeouts (make test)
├── Resources/                     # Info.plist y AppIcon.icns
├── scripts/                       # build, test, ícono y previews
└── docs/                          # PROTOCOL.md, ADDING_A_DRIVER.md e imágenes
```

## Roadmap

- [x] Lectura de batería multimarca con detección en caliente
- [x] Aviso de batería baja, preferencias e inicio de sesión
- [x] Arquitectura de configuración (`ConfigurableDriver`, ventana por dispositivo)
- [ ] Verificar en hardware los drivers 🧪 (Attack Shark, Logitech, Razer y otras variantes de AJAZZ)
- [ ] Estado de carga en el receptor AJAZZ 2.4G 8K (el byte candidato está identificado, pero falta confirmarlo)
- [ ] Más marcas: SteelSeries, HyperX, Glorious, Pulsar, Lamzu, VXE… ([busca contribuciones](CONTRIBUTING.md))
- [ ] Historial y gráfico de descarga
- [ ] Firma y notarización con Apple Developer ID
- [ ] **Configuración del mouse** (DPI, polling rate, botones, RGB, LOD…). Está **deshabilitada a propósito**: escribir comandos sin verificar puede dejar el mouse desconfigurado. Cada capacidad se habilitará por modelo solo cuando su protocolo esté capturado del driver oficial y probado en hardware real.

## Contribuir

¡Las contribuciones son bienvenidas, sobre todo los **drivers nuevos** y las **verificaciones** de los experimentales!

- Lee la [guía de contribución](CONTRIBUTING.md) y el [Código de conducta](CODE_OF_CONDUCT.md).
- Para agregar una marca, sigue [docs/ADDING_A_DRIVER.md](docs/ADDING_A_DRIVER.md).
- Para reportar un problema de seguridad, consulta [SECURITY.md](SECURITY.md).

## Créditos

Cheddar **reimplementa** protocolos que otros proyectos documentaron públicamente. **No se copió código** de ninguno de ellos, solo se usaron sus descripciones de los formatos de mensajes:

| Proyecto | Licencia | Aporte |
|---|---|---|
| [Aiacos/ajazz-control-center](https://github.com/Aiacos/ajazz-control-center) | GPL-3.0 | Consulta `0xF7` de los receptores AJAZZ "2.4G 8K" |
| [Rafael-Ibarra-Beltran/aj159-battery-plasmoid](https://github.com/Rafael-Ibarra-Beltran/aj159-battery-plasmoid) | MIT | Feature report `0x0C` de los receptores AJAZZ Compx |
| [Khabarovsk6000/Ajazz-AJ159P-Linux](https://github.com/Khabarovsk6000/Ajazz-AJ159P-Linux) | MIT | Query `0x10` y frames `C0` del receptor XCTECH |
| [Attack-Shark-Battery-KDE](https://gitlab.com/kxinha/Attack-Shark-Battery-KDE) y [daeoxide/attackshark-battery-windows](https://github.com/daeoxide/attackshark-battery-windows) | MIT | Frames pasivos `03 MM 40 ST NN` de Attack Shark |
| [Solaar](https://github.com/pwr-Solaar/Solaar) | GPL-2.0 | Referencia de las features de batería de Logitech HID++ 2.0 |
| [openrazer](https://github.com/openrazer/openrazer) | GPL-2.0 (driver) | Formato de los reports de 90 bytes de Razer |

> [!IMPORTANT]
> Este proyecto **no está afiliado ni respaldado** por AJAZZ, Attack Shark, Logitech, Razer ni Apple. Las marcas mencionadas pertenecen a sus respectivos dueños.

## 💖 Apoya el proyecto

Cheddar es **gratis y open source**, y lo seguirá siendo. Nació porque quería ver la batería de mi mouse en la Mac y no existía nada parecido. Si a ti también te sirve, estas son formas de apoyar (casi todas sin dinero):

- ⭐ **Dale una estrella al repo**: ayuda a que otras personas con Mac lo encuentren.
- 🖱️ **Reporta tu mouse** con `--list` aunque todavía no sea compatible. Cada reporte acerca un driver nuevo.
- 🧪 **Prueba un driver experimental** y cuéntanos si la lectura coincide con la oficial.
- 🛠️ **Contribuye un driver** o una mejora ([cómo empezar](CONTRIBUTING.md)).
- 📣 **Compártelo** en tu comunidad de mouses o de Mac.

<!--
Botones de donación: descomenta y completa con los usuarios reales (y también .github/FUNDING.yml).

<a href="https://github.com/sponsors/TU-USUARIO"><img src="https://img.shields.io/badge/GitHub%20Sponsors-EA4AAA?logo=githubsponsors&logoColor=white" alt="GitHub Sponsors"></a>
<a href="https://ko-fi.com/TU-USUARIO"><img src="https://img.shields.io/badge/Ko--fi-FF5E5B?logo=kofi&logoColor=white" alt="Ko-fi"></a>
<a href="https://www.buymeacoffee.com/TU-USUARIO"><img src="https://img.shields.io/badge/Buy%20Me%20a%20Coffee-FFDD00?logo=buymeacoffee&logoColor=black" alt="Buy Me a Coffee"></a>
<a href="https://www.paypal.me/TU-USUARIO"><img src="https://img.shields.io/badge/PayPal-00457C?logo=paypal&logoColor=white" alt="PayPal"></a>
-->

## Licencia

[MIT](LICENSE) © 2026 Wachitugo
