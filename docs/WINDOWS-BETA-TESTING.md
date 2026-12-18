**English** | [Español](WINDOWS-BETA-TESTING.es.md) | [Português](WINDOWS-BETA-TESTING.pt-BR.md) | [简体中文](WINDOWS-BETA-TESTING.zh-CN.md)

# Testing Cheddar on Windows (beta)

Thanks for helping! 🧀 This guide takes about 10 minutes. You don't need to know how to code.

Cheddar **only reads** the battery: it doesn't change anything on the mouse or the system, doesn't ask for administrator rights and is removed by deleting its folder.

## 1. Download and install

- **Installer (recommended):** [`Cheddar-Setup.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup.exe), or [`Cheddar-Setup-arm64.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup-arm64.exe) if your PC is ARM/Snapdragon.
- **Portable:** [`Cheddar-Windows.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows.zip) ([ARM64](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows-arm64.zip)). Unzip it into a normal folder (don't run it from inside the zip).

The installer is for your user only, doesn't need administrator rights and can be removed from **Settings → Apps → Installed apps**.

## 2. Open the app

1. Open `Cheddar-Setup.exe` (or `Cheddar.exe` from the zip).
2. If **"Windows protected your PC"** appears, click **More info** → **Run anyway**. It shows up because the app doesn't have a paid Microsoft signature.
3. In the installer, choose your language and click **Install**, then **Open Cheddar**. Next time, open it from the **Start menu**.
4. Look for the mouse icon next to the clock (if it isn't there, open the **^** arrow in the tray).

## 3. What to test

Check what works and what doesn't:

- [ ] Does the icon appear in the tray?
- [ ] When you click it, does the menu show your mouse with a percentage?
- [ ] Does the percentage match the manufacturer's official program (if you have it)?
- [ ] Unplug and plug the receiver back in: does the menu update within a few seconds?
- [ ] **Measure DPI…**: with a ruler, slide the mouse 10 cm. Is the result close to the configured DPI?
- [ ] **Measure polling rate…**: does it show a reasonable value (125 / 500 / 1000 Hz…)?
- [ ] **Preferences…**: change the low battery threshold and "Show the percentage in the icon". Are they applied?
- [ ] **Preferences → Language**: choose another language and click **Restart Cheddar**. Does the app reopen in that language?
- [ ] Any error, freeze or strange window?

## 3b. Battery on the taskbar (new in 1.3.0)

Windows hides new tray icons behind the **^** arrow. Cheddar now offers several ways to keep the battery in sight:

- [ ] **Tray icon:** it's a mouse that fills with cheese according to the battery (red when it's low); **Preferences → Window and icon** can show the number instead. Is it legible on your taskbar (dark and light theme, 100 % / 125 % / 150 % scale)?
- [ ] **Pin guide:** if the icon is hidden behind **^**, does Cheddar show a notice ("Keep the battery in sight") and a banner in **Devices**? Does **Open taskbar settings** take you to the right page? After pinning it, does the banner go away within a minute?
- [ ] **Taskbar button:** with the Cheddar window open or minimized, does the cheese of its icon match the battery, and does a red line appear when it's low? Tip: **Preferences → When closing the window → Minimize to the taskbar** keeps the button there.
- [ ] **Widget:** does a small mouse with the percentage appear next to the clock on every monitor? Try the **Widget** section: change its place, style and colors, then drag the widget along the taskbar and out of it, to leave it floating. Does it stay where you leave it after restarting Cheddar? Does it ever flicker? Does it hide in a full-screen game or video, and with an auto-hidden taskbar? Does it cover other icons? Try moving the taskbar to the top or sides (Windows 10) if you can.
- [ ] Restart File Explorer (Task Manager → Windows Explorer → Restart): do the icon and the widget come back?

Please attach a screenshot of the taskbar zone. If the pin guide doesn't behave as expected, start Cheddar from PowerShell with `$env:CHEDDAR_DEBUG_TASKBAR = "1"; .\Cheddar.exe` and attach the file `%TEMP%\cheddar-taskbar.txt`.

## 4. Send the results

1. In the Cheddar folder (with the installer: paste `%LOCALAPPDATA%\Programs\Cheddar` in File Explorer's address bar), right-click an empty area → **Open in Terminal** (or type `powershell` in File Explorer's address bar and press Enter).
2. Run these commands and copy their full output (it's in English on purpose, so every report looks the same):

   ```powershell
   .\Cheddar.exe --version | Out-Host
   .\Cheddar.exe --list | Out-Host
   .\Cheddar.exe --print | Out-Host
   ```

3. Open an issue with the **"Windows beta test"** form: <https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml> and paste everything there, along with your mouse's exact brand and model and your Windows version.

If you don't have a GitHub account, send the text to whoever asked you to test.

## 5. (Optional, advanced) Capture the protocol with Wireshark + USBPcap

This lets Cheddar learn to read (and in the future configure) mice it doesn't understand yet, for example the **DPI of the AJAZZ AJ159 Pro**. You only need the manufacturer's official program and about 15 minutes.

> The capture stores **only** the USB traffic of the mouse you pick. It contains no passwords or what you type if you filter by the mouse, but review it before sharing if you capture the whole bus.

1. **Install Wireshark** from <https://www.wireshark.org/download.html>. During setup, check **"Install USBPcap"** and restart the PC when asked.
2. **Install the official program** for your mouse (e.g. the AJAZZ driver for the AJ159 Pro) and check that it detects it.
3. **Find the mouse's VID:** run `.\Cheddar.exe --list | Out-Host` and write down your receiver's `VID:PID` (e.g. `3151:402D` → VID `0x3151`).
4. **Start capturing:** open Wireshark and double-click the **USBPcap1** interface (if there are several, use the one that shows traffic when you move the mouse).
5. **Find your mouse:** with the capture running, **unplug and plug the receiver back in** (so Windows reads its descriptors again). Type `usb.idVendor == 0x3151` in the filter bar (replace the number with your VID) and press Enter. In the packet that appears, look at the **Device address** field (`usb.device_address`), for example `7`. Then change the filter to `usb.device_address == 7` to see only your receiver's traffic.
6. **Record these actions, one at a time**, waiting ~3 seconds between them and noting the time or order:
   1. Open the official program (it reads the current configuration).
   2. Change the DPI of one stage (e.g. from 800 to 1600) and **save/apply**.
   3. Set it back to how it was.
   4. Change the polling rate (e.g. from 1000 to 500 Hz) and apply; then go back to the original value.
   5. (If available) change the debounce, LOD or sleep time, and go back to the original.
7. **Stop the capture** (red square) and save it: **File → Save As… → `pcapng` format** (for example `aj159pro-dpi.pcapng`).
8. **Send it:** upload it to a new issue (drag the file; if GitHub doesn't accept `.pcapng`, zip it) along with the list of actions and the values you used.

With that, the configuration can be implemented safely: Cheddar will only send commands that were seen in a real capture and verified on hardware (see [CONTRIBUTING](../CONTRIBUTING.md#capture-a-protocol)).
