[English](CONTRIBUTING.md) | [Español](CONTRIBUTING.es.md) | [Português](CONTRIBUTING.pt-BR.md) | **简体中文**

# 贡献指南

感谢你愿意改进 Cheddar！🧀 本指南介绍如何参与贡献，从报告你的鼠标到编写新驱动。

参与即表示你同意遵守[行为准则](CODE_OF_CONDUCT.md)。

## 目录

- [贡献方式](#贡献方式)
- [开发环境](#开发环境)
- [代码风格](#代码风格)
- [翻译](#翻译)
- [提交信息](#提交信息)
- [Pull Request](#pull-request)
- [安全规则：写入配置](#安全规则写入配置)
- [抓取协议](#抓取协议)
- [稳定签名与权限](#稳定签名与权限)

## 贡献方式

### 🖱️ 报告新鼠标

即使你的鼠标暂不支持，你的报告也是添加支持的第一步。连接接收器并打开鼠标后，运行：

```sh
/Applications/Cheddar.app/Contents/MacOS/Cheddar --list
/Applications/Cheddar.app/Contents/MacOS/Cheddar --print
```

使用 [**我的鼠标没有出现**](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) 表单提交 issue，并贴上两段输出。同时注明品牌、具体型号，以及是否有官方软件（Windows 或网页版）。在 Windows 上，请使用 `Cheddar.exe --list | more` 和 [Windows 测试版表单](https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml)。

### 🧪 验证实验性驱动

🧪 驱动是根据其他项目的文档编写的。如果你有这些鼠标：

1. 在鼠标处于不同电量时运行 `--print`。
2. 将结果与官方软件或鼠标自身的指示进行比较。
3. 在设备 issue 中说明是否一致。只要有一次硬件确认，该驱动就会升级为 ✅。

### 🛠️ 添加驱动

请按照分步指南 [docs/ADDING_A_DRIVER.zh-CN.md](docs/ADDING_A_DRIVER.zh-CN.md) 操作：识别设备、抓取协议、实现 `BatteryDriver`、编写测试并撰写文档。

### 🌍 翻译

应用和文档已提供英文、西班牙文、葡萄牙文（巴西）和简体中文版本。非常欢迎改进现有翻译或添加新语言：请参阅[翻译](#翻译)。

### 📝 文档

修正 README、`docs/PROTOCOL.md` 或本指南同样是很有价值的贡献。小改动可以直接提交 PR。

## 开发环境

要求：macOS 13 或更高版本，以及 Xcode Command Line Tools（`xcode-select --install`）。不需要完整的 Xcode，也不需要任何包管理器。

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make build      # 编译 build/Cheddar.app
make test       # 解析器和超时测试 + 翻译检查
make run        # 编译并打开应用
```

| 路径 | 内容 |
|---|---|
| `Sources/Cheddar/Drivers/` | 每个接收器家族一个文件、`HIDChannel` 以及配置架构 |
| `Sources/Cheddar/Core/` | 设备检测、模型、偏好设置、通知和本地化 |
| `Sources/Cheddar/UI/` | 菜单栏图标、菜单卡片、偏好设置和配置窗口 |
| `Resources/<语言>.lproj/` | 各语言的 `Localizable.strings` |
| `Tests/` | 无依赖测试（`make test`） |
| `scripts/` | 构建、签名、测试、翻译和链接检查、图标、预览图和发布说明 |
| `windows/` | Windows 测试版（.NET 8）；见 [windows/README.md](windows/README.md) |

提示：使用 `--list` 和 `--print` 无需打开应用即可调试驱动。

## 代码风格

- 遵循 [Swift API Design Guidelines](https://www.swift.org/documentation/api-design-guidelines/)。
- **不使用外部依赖**：只使用系统框架（AppKit、SwiftUI、IOKit、Combine……）。
- 标识符和新增注释使用英文。所有界面文本都通过 `L("English text")`（见[翻译](#翻译)）；不要在视图中直接写用户可见的字面量。
- 命令行输出（`--print`、`--list`……）保持英文，**不做**本地化，这样大家在 issue 中贴出的报告格式一致。
- 用 `///` 注释为每个驱动说明其协议并附上来源链接。
- 解析函数必须是**纯函数且为静态方法**（`static func parse(_:)`），以便测试。
- 不要在主线程上做阻塞操作：HID 读取在 `DeviceManager` 的队列中进行。
- 编译时没有警告（`make build`）。

## 翻译

源语言为**英文**：键就是英文原文本身，所以缺少翻译时会显示英文。

| 平台 | 文件 | 用法 |
|---|---|---|
| macOS | `Resources/{en,es,pt-BR,zh-Hans}.lproj/Localizable.strings` | `L("Measure DPI")`、`L("Configure %@", name)`；参数一律使用 `%@`（数字请先格式化），带格式的键中如需字面百分号请写成 `%%` |
| Windows | `windows/Cheddar.Windows/Strings.resx` + `Strings.{es,pt-BR,zh-Hans}.resx` | `L.T("Measure DPI")`、`L.T("Last checked: {0}", date)` |
| 文档 | `README.md`、`README.es.md`、`README.pt-BR.md`、`README.zh-CN.md`（`CONTRIBUTING` 和 `docs/` 采用相同命名） | 英文为主版本；每个文件顶部都要保留语言切换栏 |

添加或修改界面文本时：

1. 在代码中用 `L(…)` / `L.T(…)` 写英文原文。
2. 在**所有**语言文件中添加该键（如果无法翻译，先填英文，之后会有人翻译）。
3. 运行 `make test`：如果某种语言缺少键、占位符不一致，或发现未经过 `L()` 的字面量，`scripts/check-localization.sh` 会报错。
4. 检查较长的翻译（通常葡萄牙文最长）是否能放下：菜单卡片宽约 270 pt。

要添加**新语言**，请创建包含全部键的 `Resources/<代码>.lproj/Localizable.strings`，把代码加入 `Resources/Info.plist` 的 `CFBundleLocalizations` 和 `Sources/Cheddar/Core/Localization.swift` 的 `AppLanguage`，在 Windows 端添加 `Strings.<代码>.resx` 并更新 `SatelliteResourceLanguages`，最后把它加入 `scripts/check-localization.sh` 的 `LANGS`。

请使用自然、专业的措辞：保留 DPI、polling rate、HID、report、LOD、2.4 GHz 等术语，“receiver”译为“接收器”，“polling rate”在界面中译为“回报率”。

## 提交信息

我们使用 [Conventional Commits](https://www.conventionalcommits.org/zh-hans/v1.0.0/)：

```
<type>(<可选 scope>): <祈使语气的英文描述>
```

| 类型 | 用途 |
|---|---|
| `feat` | 新功能（例如 `feat(drivers): add SteelSeries Aerox 3 driver`） |
| `fix` | 修复 bug |
| `docs` | 仅文档 |
| `refactor` | 不改变行为的代码修改 |
| `test` | 测试 |
| `build` / `ci` | 构建脚本、Makefile 或 GitHub Actions |
| `chore` | 维护 |

## Pull Request

1. Fork 仓库，并从 `main` 创建分支：`git checkout -b feat/driver-brand-model`。
2. 完成修改，适用时附上测试。
3. 确认 `make build` 和 `make test` 无警告通过。
4. 更新 `CHANGELOG.md`（*Unreleased* 部分）和文档。
5. 按模板填写并提交 PR。如果修改了驱动，请附上在真实硬件上运行 `--print` 的输出。
6. 回应代码审查。合并时使用 squash。

保持 PR 专注：每个 PR 只包含一个驱动或一项改进。

## 安全规则：写入配置

Cheddar 默认是**只读**的。格式错误的命令可能会让鼠标配置混乱，最坏情况下甚至无法使用，直到重新刷写固件。

因此，**任何向鼠标写入配置的 PR**（DPI、回报率、按键、RGB、LOD、配置文件……）都必须满足：

1. 📼 **官方驱动的抓包证据**，且正是执行该项更改时的抓包（Windows 上用 Wireshark + USBPcap，或 WebHID 日志），附在 PR 中或提供链接。
2. 🖱️ **真实硬件测试**：更改能够生效、按预期保存并且可以撤销。请注明型号、固件版本和 VID:PID。
3. 💾 **备份与恢复**：写入前，驱动会读取并保存当前配置，并且有文档说明如何恢复。
4. 只有满足以上三点的功能才能在 `capabilities(for:)` 中声明。

不满足这些条件的 PR 不会被接受，即使代码看起来没有问题。

## 抓取协议

硬件设置（DPI 档位、回报率、LOD、按键去抖、直线修正、波纹控制、Motion Sync、休眠、RGB、配置文件以及保存在鼠标内存中的按键）需要借助官方软件的抓包，逐个型号启用。在 **配置…** 窗口中，每项设置都会说明你的型号是 *“协议已记录，未验证”*（有其他项目描述过），还是 *“此型号暂无协议”*。

**抓取方法：**

1. **网页驱动（WebHID），如果你的品牌有的话**（ATK HUB、Pulsar、VXE、LAMZU……）：在 Chrome 中打开，打开开发者工具，并在连接鼠标之前在控制台中记录发送的数据：
   ```js
   const s = HIDDevice.prototype.sendReport, f = HIDDevice.prototype.sendFeatureReport;
   HIDDevice.prototype.sendReport = function (id, d) { console.log('OUT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return s.call(this, id, d); };
   HIDDevice.prototype.sendFeatureReport = function (id, d) { console.log('FEAT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return f.call(this, id, d); };
   ```
2. **Windows 驱动：** 安装带 **USBPcap** 的 [Wireshark](https://www.wireshark.org/)，在接收器所在的总线上开始抓包，然后打开官方软件。[Windows 测试指南](docs/WINDOWS-BETA-TESTING.zh-CN.md#5可选进阶用-wireshark--usbpcap-抓取协议)中有详细步骤。
3. **每次只做一项更改**并记录下来：例如 DPI 800 → 1600，然后回报率 1000 → 500 Hz，再恢复原来的值。另外也抓一次**读取**（打开程序但不做任何更改），这样可以看到当前配置是如何读取的。
4. 提交一个[设备 issue](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml)，附上 VID:PID（`--list`）、型号、固件版本、按顺序列出的更改以及 `.pcapng` 文件或控制台日志。

有了这些，就可以在遵守[安全规则](#安全规则写入配置)的前提下实现该设置。

## 稳定签名与权限

macOS 会把隐私权限（*输入监控*、*辅助功能*）与应用的**签名**绑定。使用 *ad-hoc* 签名（`codesign --sign -`）时，每次编译的签名都不同，macOS 会把它当成另一个应用：每个版本都会丢失权限。

为避免这种情况，Cheddar 可以使用稳定的**自签名**证书“Cheddar Self-Signed”进行签名：

- `scripts/make-signing-cert.sh` 会生成证书（保存在 `signing/`，已被 git 忽略），并说明如何将其保存为 GitHub secrets（`MACOS_CERT_P12`、`MACOS_CERT_PASSWORD`）。
- 当 secrets 存在时，CI 会把证书导入临时钥匙串并用它签名；否则使用 *ad-hoc* 签名。
- 在本地，`scripts/sign.sh`（`make build`、`make dist` 和 `make dmg` 都会用到）会使用 `CODESIGN_IDENTITY` 指定的身份，或在钥匙串中存在时使用“Cheddar Self-Signed”。设置 `CODESIGN_IDENTITY=-` 可强制使用 ad-hoc 签名。

它不能替代 Apple Developer ID：Gatekeeper 仍会要求你在首次打开时点按 **打开**。它只是让应用的身份在各版本之间保持不变。

---

有疑问？欢迎发起[讨论](https://github.com/Wachitugo/cheddar/discussions)。感谢你的贡献！🧀
