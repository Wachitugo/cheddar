**English** | [Español](ADDING_A_DRIVER.es.md) | [Português](ADDING_A_DRIVER.pt-BR.md) | [简体中文](ADDING_A_DRIVER.zh-CN.md)

# How to add support for a mouse

This guide explains how to add a new brand or receiver to Cheddar.

## 1. Identify the device

Connect the receiver, turn on the mouse and run:

```sh
make build
build/Cheddar.app/Contents/MacOS/Cheddar --list
```

Write down the **VID:PID** and the collections (`Page:Usage` and the `Collections` list; `--list --verbose` also prints the report descriptor). The battery is almost always queried through a *vendor* collection (usage page `0xFF00`–`0xFFFF`), not the mouse one (`0001:0002`). On macOS a USB interface can have several collections and only the first one is the "primary": the one you need may be secondary.

For more detail (HID descriptor and report sizes):

```sh
ioreg -r -c IOHIDDevice -l | grep -A40 '"Product" = "RECEIVER NAME"' \
  | grep -E 'PrimaryUsage|Max.*ReportSize|ReportDescriptor'
```

## 2. Find out the protocol

From easiest to hardest:

1. **Look for existing documentation.** Many receivers share a chip across brands (SONiX, Compx, Beken, Xenta, XCTECH…).
   Search for the VID:PID on GitHub (`gh search code "0x1d57"`) and in projects such as Solaar, openrazer, libratbag or
   ajazz-control-center. **Don't copy code under licenses incompatible with MIT**: reimplement from the protocol description.
2. **Web driver (WebHID).** If the manufacturer has a web configurator, open it in Chrome, open DevTools → Console and
   wrap the WebHID functions to log the traffic:

   ```js
   for (const fn of ['sendReport', 'sendFeatureReport', 'receiveFeatureReport']) {
     const orig = HIDDevice.prototype[fn];
     HIDDevice.prototype[fn] = async function (...args) {
       const r = await orig.apply(this, args);
       console.log(fn, args[0], args[1] && [...new Uint8Array(args[1].buffer ?? args[1])]
         .map(b => b.toString(16).padStart(2, '0')).join(' '), r && new Uint8Array(r.buffer));
       return r;
     };
   }
   ```

   Then reload the driver page and look for the query that repeats periodically (usually the battery one).
3. **Windows driver + Wireshark/USBPcap.** Install [USBPcap](https://desowin.org/usbpcap/), capture while you open
   the official software and filter with `usb.transfer_type == 0x02 || usbhid.setup.bRequest == 0x09`.
   Compare captures at different battery levels (for example, while the mouse is charging) to identify the percentage byte.
   The [Windows beta tester guide](WINDOWS-BETA-TESTING.md#5-optional-advanced-capture-the-protocol-with-wireshark--usbpcap) walks through it step by step.

## 3. Implement the driver

Create `Sources/Cheddar/Drivers/BrandModelDriver.swift`:

```swift
import Foundation

/// Brand X with receiver Y (`VVVV:PPPP`).
/// Protocol: <describe the request and the response, and link the source>.
struct BrandModelDriver: BatteryDriver {
    let id = "brand-model"
    let displayName = "Brand (Y receiver)"
    let brand = "Brand"
    let status = DriverStatus.experimental   // switch to .verified only with a hardware test

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0xVVVV && info.productID == 0xPPPP && info.has(page: 0xFF00)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // Request through a feature report…
        channel.setFeature(reportID: 0, [0x01, 0x02] + [UInt8](repeating: 0, count: 62))
        usleep(40_000)
        guard let frame = channel.getFeature(reportID: 0, length: 64) else { return nil }
        return Self.parse(frame)
        // …or through an output report answered with an input report:
        // return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0, query) }, accept: Self.parse)
    }

    /// Pure function: easy to test in Tests/DriverTests.swift.
    static func parse(_ frame: [UInt8]) -> BatteryReading? {
        guard frame.count > 5, (1...100).contains(frame[5]) else { return nil }
        return BatteryReading(percent: Int(frame[5]), charging: nil)
    }
}
```

Then:

1. Register it in `DriverRegistry.all` (`Drivers/BatteryDriver.swift`). More specific drivers go first.
2. Add parser tests to `Tests/DriverTests.swift` using **real frames** and run `make test`.
3. Document the protocol in `docs/PROTOCOL.md` and add the row to the compatibility table of the READMEs (`README.md` and its translations).
4. If the driver adds visible texts, use `L("…")` and add them to the `Localizable.strings` files (see [Translations](../CONTRIBUTING.md#translations)).

If you also want it on Windows, port the parser to `windows/Cheddar.Core/Drivers/` with the same frames in `windows/Cheddar.Windows.Tests/`.

### Rules

- **Read-only.** Only send status queries. If you don't know what a command does, don't send it.
- **Short timeouts.** `read()` must return within a few seconds even if the mouse is asleep.
- **Strict `matches()`.** Filter by VID, PID and collection. Several VIDs are shared between keyboards and mice. Use `info.has(page:usage:)`, which checks every collection of the interface, not `info.usagePage`, which is only the primary one.
- **0 ≠ no data.** Many receivers answer 0 while they have no reading from the mouse: return `nil`.

## 4. Configuration (DPI, polling, buttons…)

Configuration is implemented with `ConfigurableDriver` (`Drivers/ConfigurableDriver.swift`):

```swift
extension BrandModelDriver: ConfigurableDriver {
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability> { [.pollingRate] }
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig? { /* … */ }
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws { /* … */ }
}
```

A capability **is only declared** when it meets all of this:

1. A capture of the **official driver**'s traffic making that change, attached to the PR.
2. A test on **real hardware**: the change applies and can be reverted.
3. A mechanism to **back up and restore** the previous configuration.

Until then, the **Configure…** window shows the capability as "Requires the manufacturer's protocol".
