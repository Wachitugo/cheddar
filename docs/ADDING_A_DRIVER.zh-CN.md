[English](ADDING_A_DRIVER.md) | [Español](ADDING_A_DRIVER.es.md) | [Português](ADDING_A_DRIVER.pt-BR.md) | **简体中文**

# 如何为鼠标添加支持

本指南介绍如何为 Cheddar 添加新品牌或新接收器。

## 1. 识别设备

连接接收器、打开鼠标，然后运行：

```sh
make build
build/Cheddar.app/Contents/MacOS/Cheddar --list
```

记下 **VID:PID** 和各个集合（`Page:Usage` 以及 `Collections` 列表；`--list --verbose` 还会打印报告描述符）。电量几乎总是通过厂商自定义（*vendor*）集合（usage page `0xFF00`–`0xFFFF`）查询，而不是鼠标集合（`0001:0002`）。在 macOS 上，一个 USB 接口可能有多个集合，只有第一个是“主集合”：你需要的那个可能是次要集合。

查看更多细节（HID 描述符和报告大小）：

```sh
ioreg -r -c IOHIDDevice -l | grep -A40 '"Product" = "接收器名称"' \
  | grep -E 'PrimaryUsage|Max.*ReportSize|ReportDescriptor'
```

## 2. 弄清协议

按难度从低到高：

1. **查找现有文档。** 许多接收器在不同品牌间共用芯片（SONiX、Compx、Beken、Xenta、XCTECH……）。
   在 GitHub 上搜索 VID:PID（`gh search code "0x1d57"`），并查看 Solaar、openrazer、libratbag 或
   ajazz-control-center 等项目。**不要复制与 MIT 许可证不兼容的代码**：请根据协议描述重新实现。
2. **网页驱动（WebHID）。** 如果厂商有网页版配置工具，在 Chrome 中打开它，打开 DevTools → Console，
   包装 WebHID 函数以记录通信：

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

   然后刷新驱动页面，找出周期性重复的查询（通常就是电量查询）。
3. **Windows 驱动 + Wireshark/USBPcap。** 安装 [USBPcap](https://desowin.org/usbpcap/)，在打开官方软件时抓包，
   并使用 `usb.transfer_type == 0x02 || usbhid.setup.bRequest == 0x09` 过滤。
   比较不同电量下的抓包（例如在鼠标充电时），找出表示百分比的字节。
   [Windows 测试指南](WINDOWS-BETA-TESTING.zh-CN.md#5可选进阶用-wireshark--usbpcap-抓取协议)中有分步说明。

## 3. 实现驱动

创建 `Sources/Cheddar/Drivers/BrandModelDriver.swift`：

```swift
import Foundation

/// Brand X with receiver Y (`VVVV:PPPP`).
/// Protocol: <describe the request and the response, and link the source>.
struct BrandModelDriver: BatteryDriver {
    let id = "brand-model"
    let displayName = "Brand (Y receiver)"
    let brand = "Brand"
    let status = DriverStatus.experimental   // 只有经过硬件测试才改为 .verified

    func matches(_ info: HIDDeviceInfo) -> Bool {
        info.vendorID == 0xVVVV && info.productID == 0xPPPP && info.has(page: 0xFF00)
    }

    func read(_ info: HIDDeviceInfo) -> BatteryReading? {
        guard let channel = HIDChannel(info) else { return nil }
        // 通过 feature report 发送请求……
        channel.setFeature(reportID: 0, [0x01, 0x02] + [UInt8](repeating: 0, count: 62))
        usleep(40_000)
        guard let frame = channel.getFeature(reportID: 0, length: 64) else { return nil }
        return Self.parse(frame)
        // ……或通过 output report 发送、在 input report 中接收响应：
        // return channel.listen(timeout: 1, send: { channel.setOutput(reportID: 0, query) }, accept: Self.parse)
    }

    /// 纯函数：方便在 Tests/DriverTests.swift 中测试。
    static func parse(_ frame: [UInt8]) -> BatteryReading? {
        guard frame.count > 5, (1...100).contains(frame[5]) else { return nil }
        return BatteryReading(percent: Int(frame[5]), charging: nil)
    }
}
```

然后：

1. 在 `DriverRegistry.all`（`Drivers/BatteryDriver.swift`）中注册它。越具体的驱动越靠前。
2. 在 `Tests/DriverTests.swift` 中使用**真实数据帧**为解析器添加测试，并运行 `make test`。
3. 在 `docs/PROTOCOL.md`（英文）中记录协议，并在各 README（`README.md` 及其译本）的兼容性表格中添加对应行。
4. 如果驱动包含新的可见文本，请使用 `L("…")` 并把它们加入各 `Localizable.strings`（见[翻译](../CONTRIBUTING.zh-CN.md#翻译)）。

如果也想在 Windows 上支持，请把解析器移植到 `windows/Cheddar.Core/Drivers/`，并在 `windows/Cheddar.Windows.Tests/` 中使用相同的数据帧测试。

### 规则

- **只读。** 只发送状态查询。如果不清楚某个命令的作用，就不要发送。
- **短超时。** 即使鼠标处于休眠，`read()` 也必须在几秒内返回。
- **严格的 `matches()`。** 按 VID、PID 和集合过滤。有些 VID 被键盘和鼠标共用。请使用 `info.has(page:usage:)`（检查接口的所有集合），而不是只代表主集合的 `info.usagePage`。
- **0 ≠ 无数据。** 很多接收器在尚未读到鼠标数据时会返回 0：此时请返回 `nil`。

## 4. 配置（DPI、回报率、按键……）

配置功能通过 `ConfigurableDriver`（`Drivers/ConfigurableDriver.swift`）实现：

```swift
extension BrandModelDriver: ConfigurableDriver {
    func capabilities(for info: HIDDeviceInfo) -> Set<MouseCapability> { [.pollingRate] }
    func readConfig(_ info: HIDDeviceInfo) -> MouseConfig? { /* … */ }
    func apply(_ change: ConfigChange, to info: HIDDeviceInfo) throws { /* … */ }
}
```

只有满足以下全部条件，才能**声明**某项功能：

1. 附在 PR 中的、**官方驱动**执行该更改时的通信抓包。
2. 在**真实硬件**上测试：更改能够生效并且可以撤销。
3. 具备**备份和恢复**原有配置的机制。

在此之前，**配置…** 窗口会将该功能显示为“需要厂商协议”。
