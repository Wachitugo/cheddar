[English](WINDOWS-BETA-TESTING.md) | [Español](WINDOWS-BETA-TESTING.es.md) | [Português](WINDOWS-BETA-TESTING.pt-BR.md) | **简体中文**

# Windows 版 Cheddar 测试指南（测试版）

感谢你的帮助！🧀 本指南大约需要 10 分钟，不需要会编程。

Cheddar **只读取**电量：不会更改鼠标或系统的任何设置，不需要管理员权限，删除文件夹即可卸载。

## 1. 下载与安装

- **安装程序（推荐）：** [`Cheddar-Setup.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup.exe)；如果你的电脑是 ARM/骁龙，请下载 [`Cheddar-Setup-arm64.exe`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Setup-arm64.exe)。
- **便携版：** [`Cheddar-Windows.zip`](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows.zip)（[ARM64](https://github.com/Wachitugo/cheddar/releases/latest/download/Cheddar-Windows-arm64.zip)）。请解压到普通文件夹（不要直接在压缩包里运行）。

安装程序只为当前用户安装，不需要管理员权限，可以在 **设置 → 应用 → 已安装的应用** 中卸载。

## 2. 打开应用

1. 打开 `Cheddar-Setup.exe`（或压缩包里的 `Cheddar.exe`）。
2. 如果出现 **“Windows 已保护你的电脑”**，点击 **更多信息** → **仍要运行**。出现这个提示是因为应用没有付费的微软签名。
3. 在安装程序中选择语言，一直点击 **下一步** 直到 **完成**：Cheddar 会自动打开。以后可以从**开始菜单**打开它。
4. 在时钟旁边找到鼠标图标（如果没有，请打开托盘里的 **^** 箭头）。

## 3. 测试项目

请勾选哪些正常、哪些不正常：

- [ ] 托盘中是否出现了图标？
- [ ] 点击后，菜单是否显示了你的鼠标和电量百分比？
- [ ] 百分比是否与厂商官方程序（如果有）一致？
- [ ] 拔下接收器再插回：菜单是否在几秒内更新？
- [ ] **测量 DPI…**：用尺子把鼠标滑动 10 厘米。结果是否接近你设置的 DPI？
- [ ] **测量回报率…**：显示的数值是否合理（125 / 500 / 1000 Hz……）？
- [ ] **偏好设置…**：修改低电量阈值和“在图标中显示百分比”。是否生效？
- [ ] **偏好设置 → 语言**：选择其他语言并点击 **重新启动 Cheddar**。应用是否以该语言重新打开？
- [ ] 是否有任何错误、卡死或异常窗口？

## 4. 提交结果

1. 在 Cheddar 文件夹（使用安装程序时：在文件资源管理器地址栏粘贴 `%LOCALAPPDATA%\Programs\Cheddar`）的空白处点击右键 → **在终端中打开**（或在文件资源管理器的地址栏输入 `powershell` 并按 Enter）。
2. 运行以下命令并复制完整输出（输出特意保持英文，以便所有报告格式一致）：

   ```powershell
   .\Cheddar.exe --version | Out-Host
   .\Cheddar.exe --list | Out-Host
   .\Cheddar.exe --print | Out-Host
   ```

3. 使用 **“Windows 测试版反馈”** 表单提交 issue：<https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml>，把以上内容连同鼠标的确切品牌和型号以及你的 Windows 版本一起贴进去。

如果你没有 GitHub 账号，把这些文字发给请你测试的人即可。

## 5.（可选，进阶）用 Wireshark + USBPcap 抓取协议

这能帮助 Cheddar 学会读取（将来还能配置）它目前还不认识的鼠标，例如 **AJAZZ AJ159 Pro 的 DPI**。只需要厂商的官方程序和大约 15 分钟。

> 抓包**只**保存你所选鼠标的 USB 流量。如果按鼠标过滤，其中不会包含密码或你输入的内容；但如果你抓取了整条总线，分享前请先检查。

1. 从 <https://www.wireshark.org/download.html> **安装 Wireshark**。安装时勾选 **“Install USBPcap”**，并在提示时重启电脑。
2. **安装鼠标的官方程序**（例如 AJAZZ 为 AJ159 Pro 提供的驱动），并确认它能识别鼠标。
3. **找到鼠标的 VID：** 运行 `.\Cheddar.exe --list | Out-Host`，记下接收器的 `VID:PID`（例如 `3151:402D` → VID `0x3151`）。
4. **开始抓包：** 打开 Wireshark，双击 **USBPcap1** 接口（如果有多个，选择移动鼠标时有流量的那个）。
5. **找到你的鼠标：** 抓包进行时，**拔下接收器再插回**（这样 Windows 会重新读取描述符）。在过滤栏输入 `usb.idVendor == 0x3151`（把数字换成你的 VID）并按 Enter。在出现的数据包中查看 **Device address** 字段（`usb.device_address`），例如 `7`。然后把过滤条件改为 `usb.device_address == 7`，只显示你的接收器的流量。
6. **逐项录制以下操作**，每项之间等待约 3 秒，并记下时间或顺序：
   1. 打开官方程序（它会读取当前配置）。
   2. 修改某一档的 DPI（例如从 800 改为 1600）并 **保存/应用**。
   3. 改回原来的设置。
   4. 修改回报率（例如从 1000 改为 500 Hz）并应用，然后改回原值。
   5. （如果有）修改按键去抖、LOD 或休眠时间，然后改回原值。
7. **停止抓包**（红色方块）并保存：**文件 → 另存为… → `pcapng` 格式**（例如 `aj159pro-dpi.pcapng`）。
8. **发送：** 把文件上传到一个新 issue（直接拖入；如果 GitHub 不接受 `.pcapng`，请压缩成 `.zip`），并附上操作列表和你使用的数值。

有了这些，就可以安全地实现配置功能：Cheddar 只会发送在真实抓包中出现过、并在硬件上验证过的命令（见 [CONTRIBUTING](../CONTRIBUTING.zh-CN.md#抓取协议)）。
