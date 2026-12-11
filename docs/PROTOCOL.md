# Protocolos de batería

Este documento describe cómo Cheddar consulta la batería en cada familia de receptores.
Todos los drivers son **de solo lectura**: envían consultas de estado y nunca comandos de configuración.

Notación: los bytes van en hexadecimal. "Feature report" y "output report" se refieren a los tipos de report HID
(`IOHIDDeviceSetReport`/`IOHIDDeviceGetReport` en macOS).

---

## AJAZZ "2.4G 8K" (VID `0x3151`, chip SONiX) · ✅ verificado

Verificado con un **AJAZZ AJ159 Pro** y el receptor `3151:402D` ("AJAZZ 2.4G 8K") en macOS 26.

### Descriptor HID observado

El receptor expone tres colecciones:

| Usage page / usage | Uso | Reports |
|---|---|---|
| `0x0001 / 0x0002` | Mouse (botones, X/Y, rueda) | Input de 7 bytes, sin report ID |
| `0x000C / 0x0001` | Consumer control + teclado + **vendor `0xFFFF` con report ID 5** (input de 3 bytes) | Report IDs 3, 2, 7 y 5 |
| `0xFFFF / 0x0002` | **Canal de control vendor** | Feature de 64 bytes, **sin report ID** |

Descriptor de la colección de control:

```
06 FF FF  09 02  A1 01  09 02  15 80  25 7F  95 40  75 08  B1 02  C0
```

### Secuencia de lectura

1. `SET_FEATURE` con report ID `0x00` y 64 bytes: `F7 00 00 … 00`.
   Es la consulta de estado ("heartbeat") que el software oficial envía ~1 vez por segundo. Hace que el
   receptor consulte al mouse por 2.4 GHz y actualice su report de estado.
2. Esperar ~40 ms.
3. `GET_FEATURE` con report ID `0x00` y 64 bytes.

### Frame de respuesta

```
00 00 64 01 01 01 02 00 00 …
00 00 64 01 00 01 02 00 00 …
```

| Byte | Significado |
|---|---|
| 0–1 | `00 00` en un frame válido (si no son cero, es basura transitoria tras reconectar y se descarta) |
| **2** | **Batería en %** (`0x64` = 100). `0` significa que el receptor aún no recibió dato del mouse, **no** 0 % |
| 3 | Desconocido; `01` en todas las capturas |
| 4 | Desconocido; alterna entre `01` y `00`. Puede ser el estado del enlace o de carga, **sin confirmar** |
| 5–6 | Desconocido (`01 02`) |

Origen: la consulta `0xF7` está documentada por
[Aiacos/ajazz-control-center](https://github.com/Aiacos/ajazz-control-center) (`docs/protocols/mouse/aj_series_opcode_table.md`).
Cheddar la reimplementa sin usar su código.

---

## AJAZZ Compx (VID `0x248A`, PID `0x5B2F` / `0x5B2E`) · 🧪 experimental

- Feature report `0x0C` de 33 bytes.
- Petición: `0C 01 20 00 <seq> 00 …`. El receptor **ignora una petición con la misma secuencia que la anterior**,
  así que se usa una aleatoria.
- Respuesta (`GET_FEATURE 0x0C`): `rx[2] == 0x20`, `rx[6]` es la longitud (0 = sin dato), `rx[0x12]` la batería en %
  y `rx[0x13]` el estado (1 = cargando, 2 = llena, 0 = descargando).

Fuente: [aj159-battery-plasmoid](https://github.com/Rafael-Ibarra-Beltran/aj159-battery-plasmoid) (MIT), que a su vez cita a whiskerd.

## AJAZZ XCTECH (VID `0x249A`, PID `0x5C2F`) · 🧪 experimental

- Interfaz vendor (en Linux, `MI_02`). Output report de 33 bytes `00 10 00 …` (query "device info").
- Respuesta (input): `10 00 01 <len> <devId ×4 ASCII> … <batería en el byte 13>`. Por ejemplo, `devId = "M620"` para la familia AJ159.
- El receptor además envía por su cuenta frames `C0 <enlace> <pct>`. Solo cuentan si `enlace != 0`, porque `C0 00` es eco de comandos.

Fuente: [Ajazz-AJ159P-Linux](https://github.com/Khabarovsk6000/Ajazz-AJ159P-Linux) (MIT).

## Attack Shark, receptor Xenta (VID `0x1D57`, PID `0xFA60` / `0xFA65`) · 🧪 experimental

Es un protocolo **pasivo**: no se envía nada. La colección con usage page `0x000A` emite cada ~2 s:

```
03 MM 40 ST NN
```

| Byte | Significado |
|---|---|
| `03` | Report ID |
| `MM` | Modelo (`55` X11, `4E` X3 Max, `E5` V3 Pro, `24` V6, `10` X6/R1) |
| `40` | Frame de batería (`41` en algunas variantes) |
| `ST` | `01` con batería, `02` conectado sin cargar, `03` cargando |
| `NN` | Batería en %. El X6/R1 la informa **en decenas** (0–10) |

Justo después de reconectar puede llegar un `03 MM 40 01 64` (100 %) falso, por eso se exigen dos frames iguales seguidos.

Fuentes: [Attack-Shark-Battery-KDE](https://gitlab.com/kxinha/Attack-Shark-Battery-KDE) y
[attackshark-battery-windows](https://github.com/daeoxide/attackshark-battery-windows) (MIT).

## Logitech HID++ 2.0 (VID `0x046D`) · 🧪 experimental

- Colección vendor `0xFF00 / 0x0002` (long reports `0x11` de 20 bytes):
  `11 <devIdx> <featIdx> <func<<4 | swId> <parámetros ×16>`.
- `devIdx`: `0xFF` en conexión directa (cable o Bluetooth), `1–6` para dispositivos conectados a un receptor.
- `IRoot` (featIdx `0x00`), función 0 `getFeature(featureId)`: devuelve el índice de la feature (0 = no soportada).
- Features de batería, en orden de preferencia:
  - `0x1004` Unified Battery → función 1 `getStatus`: `[soc %, niveles, estado de carga, …]`
  - `0x1000` Battery Level Status → función 0: `[nivel %, siguiente nivel, estado]`
  - `0x1001` Battery Voltage → función 0: `[mV alto, mV bajo, flags]` (se convierte a % con una curva LiPo aproximada)
- Errores: featIdx `0x8F` (HID++ 1.0, p. ej. no hay dispositivo en ese índice) o `0xFF` (HID++ 2.0).

Referencia: la especificación pública de HID++ 2.0 y [Solaar](https://github.com/pwr-Solaar/Solaar).

## Razer (VID `0x1532`) · 🧪 experimental

Feature report de 90 bytes con report ID 0:

```
status | transactionID | remaining(2) | protocolType | dataSize | class | command | args[80] | crc | 0
```

- Batería: clase `0x07`, comando `0x80` → `args[1]` (0–255) escalado a %.
- Carga: clase `0x07`, comando `0x84` → `args[1] == 1`.
- `crc` = XOR de los bytes 2…87. Respuesta correcta: `status == 0x02` (`0x01` = ocupado).
- `transactionID`: `0x1F` en los inalámbricos recientes y `0xFF`/`0x3F` en otros. Se prueban en ese orden.

Referencia: formato documentado por [openrazer](https://github.com/openrazer/openrazer).

## Bluetooth y dispositivos nativos · ✅

macOS publica la propiedad `BatteryPercent` en el IORegistry para el Magic Mouse y otros mouses Bluetooth que reconoce.
Cheddar la lee con `IORegistryEntrySearchCFProperty` sin comunicarse con el dispositivo.

## SteelSeries (VID `0x1038`) · 🧪 experimental

Fuentes: [flozz/rivalcfg](https://github.com/flozz/rivalcfg) (WTFPL), [3F3Feng/trafficmonitor-mousemonitor](https://github.com/3F3Feng/trafficmonitor-mousemonitor) (MIT), [HaloBattery](https://github.com/HeyOkay/HaloBattery) (MIT).

- Colección vendor `0xFFC0`. Output report sin ID de 64 bytes; la respuesta llega como input report.
- **Aerox 3/5/9 y Prime**: `92` por cable, `D2` (= `92 | 0x40`) por el receptor. Respuesta `<eco> <nivel>`: bit 7 = cargando, bits 0–6 = paso 1–21 → `(v − 1) × 5` %. Si el valor es mayor que 21, ya es el porcentaje. `0` = mouse dormido. Ejemplo confirmado: `d2 04` = 15 %.
- **Rival 3 Wireless / Rival 650**: `AA 01`. Respuesta `<nivel> ? <carga>` (rivalcfg) o `AA <nivel> ? <carga>` (steel-mouse).

## HyperX (VID `0x03F0`) · 🧪 experimental

- **Pulsefire Haste Wireless** (`028E` receptor, `048E` cable), de [okms/haste-control](https://github.com/okms/haste-control) (MIT, verificado en macOS). Colección `0xFF00`/`0x01`, output sin ID de 64 bytes `51 00…`. Respuesta `51 00 00 09 <nivel> <carga> <umbral> … <mV LE>`. La respuesta `51 … 02 EC AC` significa "sin datos" (mouse dormido).
- **Pulsefire Haste 2 Wireless** (`0D97`, `0F98`), protocolo NGENUITY documentado por HaloBattery. Output con report ID `0x50`: `50 02 00…`. Respuesta con ID `0x51`: `51 02 <nivel> <estado> <temp i16> <mV u16>`. Estado: 0 no carga, 1 cargando, 2 llena, 3 error, `FF` desconocido.

## Glorious y LAMZU Maya X (Sinowealth) · 🧪 experimental

Fuentes: HaloBattery (MIT, confirmado en Model O, O- y Maya X), [Ryu-CZ/hid-glorious-battery](https://github.com/Ryu-CZ/hid-glorious-battery) y [korkje/mxw](https://github.com/korkje/mxw).

- Feature report 0 de 64 bytes (colección `0xFFFF` o `0xFFA0`).
- `SET_FEATURE`: `00 00 02 02 00 83` + ceros. Espera ~100 ms.
- `GET_FEATURE`: `A1 00 02 02 00 83 <carga> <nivel>`. El primer byte indica el estado: `A1` despierto, `A2` despertando, `A4` dormido. Solo `A1` con `83` es una lectura válida.
- El report es un buzón compartido. Si SignalRGB u otra app escribe en él, la respuesta no trae `83` y se descarta.

## Receptores Compx: Pulsar, VXE / ATK, LAMZU Atlantis, VGN, Zaopin, Teevolution · 🧪 experimental

Fuentes: [sizzlins/vxe-mouse-battery](https://github.com/sizzlins/vxe-mouse-battery) (MIT, verificado en VXE R1 PRO) y HaloBattery (MIT, confirmado en varios modelos), a partir de andrewrabert/python-pulsar-mouse-tool.

- Colección `0xFF02`/`0x0002`, report ID `0x08`, paquete de 16 bytes en el output y en el input.
- Paquete: `<cmd> <status> <addr lo> <addr hi> <len> <payload ×10> <checksum>`, con `checksum = 0x55 − (0x08 + suma(bytes 0…14))`.
- `GetBatteryLevel` = `0x04`. Petición: `08 04 00…00 49`.
- Respuesta: `08 04 00 00 00 02 <nivel> <carga> <mV hi> <mV lo> … <checksum>`. Ejemplo: `… 5F 01 10 3B` = 95 %, cargando, 4155 mV. Si el checksum no coincide, la respuesta se descarta.

## Ninjutso Sora V3 (VID `0x093A`) · 🧪 experimental

Fuente: HaloBattery (MIT), a partir de OpenMouse-Project/mouse-protocol.

- Colección `0xFF01`, feature report `0x06`.
- Batería: `06 12 00 00 01 00…`. Carga: `06 11 00 00 01 00…`.
- Respuesta: `06 <cmd> 00 00 01 00 01 00 <valor>`.

## Darmoshark, receptor Nordic (VID `0x1915`) · 🧪 experimental

Fuentes: [ayasaki-exs/darmoshark-battery](https://github.com/ayasaki-exs/darmoshark-battery) (GPL-2.0, solo se usó la descripción) y HaloBattery (MIT, confirmado en N5).

- Colección `0xFF0A`/`0x0001`, output e input sin ID de 64 bytes.
- Petición: `41 00 81 01` por el receptor o `01 00 81 01` por cable, seguida de ceros. El checksum en el byte 63 hace que la suma del report completo sea `0xA1`.
- Respuesta: `(r[0] & 0x3F) == 1` y `r[3] == 1`. Si `r[6..7] == 15 19`, el nivel está en `r[11]`; si no, en `r[6]`. El byte de carga todavía no está descifrado.
