[English](WINDOWS-BETA-TESTING.md) | **Español** | [Português](WINDOWS-BETA-TESTING.pt-BR.md) | [简体中文](WINDOWS-BETA-TESTING.zh-CN.md)

# Guía para probar Cheddar en Windows (beta)

¡Gracias por ayudar! 🧀 Esta guía toma unos 10 minutos. No necesitas saber programar.

Cheddar **solo lee** la batería: no cambia nada del mouse ni del sistema, no pide permisos de administrador y se quita borrando la carpeta.

## 1. Descargar e instalar

- **Instalador (recomendado):** [`Cheddar-Setup.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup.exe), o [`Cheddar-Setup-arm64.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup-arm64.exe) si tu PC es ARM/Snapdragon.
- **Portable:** [`Cheddar-Windows.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows.zip) ([ARM64](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows-arm64.zip)). Descomprímelo en una carpeta normal (no lo ejecutes desde dentro del zip).

El instalador es solo para tu usuario, no pide permisos de administrador y se quita desde **Configuración → Aplicaciones → Aplicaciones instaladas**.

## 2. Abrir la app

1. Abre `Cheddar-Setup.exe` (o `Cheddar.exe` del zip).
2. Si aparece **"Windows protegió su PC"**, haz clic en **Más información** → **Ejecutar de todas formas**. Aparece porque la app no tiene una firma de pago de Microsoft.
3. En el instalador, elige tu idioma y pulsa **Instalar**, y después **Abrir Cheddar**. Las próximas veces, ábrelo desde el **menú Inicio**.
4. Busca el ícono del mouse junto al reloj (si no está, abre la flecha **^** de la bandeja).

## 3. Qué probar

Marca lo que funcione y lo que no:

- [ ] ¿Aparece el ícono en la bandeja?
- [ ] Al hacer clic, ¿el menú muestra tu mouse con un porcentaje?
- [ ] ¿El porcentaje coincide con el del programa oficial del fabricante (si lo tienes)?
- [ ] Desconecta y vuelve a conectar el receptor: ¿el menú se actualiza en unos segundos?
- [ ] **Medir DPI…**: con una regla, desliza el mouse 10 cm. ¿El resultado se parece al DPI configurado?
- [ ] **Medir polling rate…**: ¿muestra un valor razonable (125 / 500 / 1000 Hz…)?
- [ ] **Preferencias…**: cambia el umbral de batería baja y "Mostrar el porcentaje en el ícono". ¿Se aplica?
- [ ] **Preferencias → Idioma**: elige otro idioma y pulsa **Reiniciar Cheddar**. ¿La app vuelve a abrirse en ese idioma?
- [ ] ¿Algún error, cuelgue o ventana extraña?

## 3b. Batería en la barra de tareas (nuevo en 1.3.0)

Windows oculta los íconos nuevos detrás de la flecha **^**. Cheddar ahora ofrece varias formas de tener la batería a la vista:

- [ ] **Ícono de la bandeja:** es un mouse que se llena de queso según la batería (rojo cuando está baja); en **Preferencias → Ventana e ícono** puedes mostrar el número en su lugar. ¿Se distingue bien en tu barra de tareas (tema oscuro y claro, escala 100 % / 125 % / 150 %)?
- [ ] **Guía para fijarlo:** si el ícono está oculto detrás de **^**, ¿Cheddar muestra un aviso («Ten la batería siempre a la vista») y un banner en **Dispositivos**? ¿**Abrir configuración de la barra de tareas** te lleva a la página correcta? Después de fijarlo, ¿desaparece el banner en menos de un minuto?
- [ ] **Botón de la barra de tareas:** con la ventana de Cheddar abierta o minimizada, ¿el queso de su ícono corresponde a la batería, y aparece una línea roja cuando está baja? Consejo: **Preferencias → Al cerrar la ventana → Minimizar a la barra de tareas** deja el botón ahí.
- [ ] **Widget:** ¿aparece un mouse pequeño con el porcentaje junto al reloj en todos los monitores? Prueba la sección **Widget**: cambia su lugar, estilo y colores, y después arrástralo por la barra de tareas y fuera de ella, para dejarlo flotando. ¿Sigue donde lo dejaste al reiniciar Cheddar? ¿Parpadea alguna vez? ¿Se oculta con un juego o video a pantalla completa y con la barra de tareas en ocultación automática? ¿Tapa otros íconos? Si puedes, prueba la barra arriba o a los lados (Windows 10).
- [ ] Reinicia el Explorador de Windows (Administrador de tareas → Explorador de Windows → Reiniciar): ¿vuelven el ícono y el widget?

Adjunta una captura de la zona de la barra de tareas. Si la guía para fijar el ícono no se comporta como esperas, abre Cheddar desde PowerShell con `$env:CHEDDAR_DEBUG_TASKBAR = "1"; .\Cheddar.exe` y adjunta el archivo `%TEMP%\cheddar-taskbar.txt`.

## 4. Enviar los resultados

1. En la carpeta de Cheddar (con el instalador: pega `%LOCALAPPDATA%\Programs\Cheddar` en la barra de direcciones del Explorador), haz clic derecho en un espacio vacío → **Abrir en Terminal** (o escribe `powershell` en la barra de direcciones del Explorador y pulsa Enter).
2. Ejecuta y copia la salida completa de estos comandos (la salida está en inglés a propósito, para que todos los reportes sean iguales):

   ```powershell
   .\Cheddar.exe --version | Out-Host
   .\Cheddar.exe --list | Out-Host
   .\Cheddar.exe --print | Out-Host
   ```

3. Abre un issue con la plantilla **"Prueba de la beta de Windows"**: <https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml> y pega ahí todo, junto con la marca y el modelo exactos de tu mouse y tu versión de Windows.

Si no tienes cuenta de GitHub, mándale el texto a quien te pidió la prueba.

## 5. (Opcional, avanzado) Capturar el protocolo con Wireshark + USBPcap

Esto sirve para que Cheddar aprenda a leer (y en el futuro configurar) mouses que todavía no entiende, por ejemplo el **DPI del AJAZZ AJ159 Pro**. Solo hace falta el programa oficial del fabricante y unos 15 minutos.

> La captura guarda **solo** el tráfico USB del mouse que elijas. No contiene contraseñas ni lo que escribes si filtras por el mouse, pero revísala antes de compartirla si capturas todo el bus.

1. **Instala Wireshark** desde <https://www.wireshark.org/download.html>. Durante la instalación, marca **"Install USBPcap"** y reinicia el PC cuando lo pida.
2. **Instala el programa oficial** de tu mouse (p. ej. el driver de AJAZZ para el AJ159 Pro) y comprueba que lo detecta.
3. **Averigua el VID del mouse:** ejecuta `.\Cheddar.exe --list | Out-Host` y apunta el `VID:PID` de tu receptor (p. ej. `3151:402D` → VID `0x3151`).
4. **Empieza a capturar:** abre Wireshark y haz doble clic en la interfaz **USBPcap1** (si hay varias, usa la que muestre tráfico al mover el mouse).
5. **Encuentra tu mouse:** con la captura en marcha, **desconecta y vuelve a conectar el receptor** (así Windows vuelve a leer sus descriptores). Escribe en la barra de filtro `usb.idVendor == 0x3151` (cambia el número por tu VID) y pulsa Enter. En el paquete que aparece, mira el campo **Device address** (`usb.device_address`), por ejemplo `7`. Luego cambia el filtro a `usb.device_address == 7` para ver solo el tráfico de tu receptor.
6. **Graba estas acciones, de una en una**, esperando ~3 segundos entre cada una y anotando la hora o el orden:
   1. Abrir el programa oficial (lee la configuración actual).
   2. Cambiar el DPI de una etapa (p. ej. de 800 a 1600) y **guardar/aplicar**.
   3. Volver a dejarlo como estaba.
   4. Cambiar el polling rate (p. ej. de 1000 a 500 Hz) y aplicar; luego volver al valor original.
   5. (Si existe) cambiar el debounce, el LOD o el tiempo de reposo, y volver al original.
7. **Detén la captura** (cuadrado rojo) y guárdala: **Archivo → Guardar como… → formato `pcapng`** (por ejemplo `aj159pro-dpi.pcapng`).
8. **Envíala:** súbela a un issue nuevo (arrastra el archivo; si GitHub no acepta `.pcapng`, comprímelo en `.zip`) junto con la lista de acciones y los valores que usaste.

Con eso se puede implementar la configuración de forma segura: Cheddar solo enviará comandos que se hayan visto en una captura real y verificado en hardware (ver [CONTRIBUTING](../CONTRIBUTING.es.md#capturar-protocolo)).
