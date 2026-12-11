**English** | [Español](CONTRIBUTING.es.md) | [Português](CONTRIBUTING.pt-BR.md) | [简体中文](CONTRIBUTING.zh-CN.md)

# Contributing guide

Thanks for wanting to improve Cheddar! 🧀 This guide explains how to contribute, from reporting your mouse to writing a new driver.

By participating you agree to the [Code of Conduct](CODE_OF_CONDUCT.md).

## Table of contents

- [Ways to contribute](#ways-to-contribute)
- [Development environment](#development-environment)
- [Code style](#code-style)
- [Translations](#translations)
- [Commits](#commits)
- [Pull requests](#pull-requests)
- [Safety rule: writing configuration](#safety-rule-writing-configuration)
- [Capture a protocol](#capture-a-protocol)
- [Stable signing and permissions](#stable-signing-and-permissions)

## Ways to contribute

### 🖱️ Report a new mouse

Even if your mouse isn't supported yet, your report is the first step to adding it. With the receiver connected and the mouse on, run:

```sh
/Applications/Cheddar.app/Contents/MacOS/Cheddar --list
/Applications/Cheddar.app/Contents/MacOS/Cheddar --print
```

Open an issue with the [**My mouse isn't listed**](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) form and paste both outputs. Also include the brand, the exact model and whether official software exists (Windows or web). On Windows, use `Cheddar.exe --list | more` and the [Windows beta form](https://github.com/Wachitugo/cheddar/issues/new?template=windows_beta.yml).

### 🧪 Verify an experimental driver

🧪 drivers were written from other projects' documentation. If you have one of those mice:

1. Run `--print` with the mouse at different charge levels.
2. Compare the result with the official software or the mouse's own indicator.
3. Comment on a device issue whether it matches. With one hardware confirmation, the driver becomes ✅.

### 🛠️ Add a driver

Follow the step-by-step guide [docs/ADDING_A_DRIVER.md](docs/ADDING_A_DRIVER.md): identify the device, capture the protocol, implement `BatteryDriver`, write tests and document it.

### 🌍 Translations

The app and the documentation are available in English, Spanish, Portuguese (Brazil) and Simplified Chinese. Fixes to existing translations and new languages are very welcome; see [Translations](#translations).

### 📝 Documentation

Fixes to the README, `docs/PROTOCOL.md` or this guide are valuable contributions too. For small changes you can open the PR directly.

## Development environment

Requirements: macOS 13 or later and the Xcode Command Line Tools (`xcode-select --install`). Full Xcode and package managers aren't needed.

```sh
git clone https://github.com/Wachitugo/cheddar.git
cd cheddar
make build      # builds build/Cheddar.app
make test       # parser and timeout tests + localization check
make run        # builds and opens the app
```

| Path | Contents |
|---|---|
| `Sources/Cheddar/Drivers/` | One file per receiver family, `HIDChannel` and the configuration architecture |
| `Sources/Cheddar/Core/` | Device detection, models, preferences, notifications and localization |
| `Sources/Cheddar/UI/` | Menu bar icon, menu cards, preferences and configuration window |
| `Resources/<lang>.lproj/` | `Localizable.strings` for each language |
| `Tests/` | Dependency-free tests (`make test`) |
| `scripts/` | Build, signing, tests, localization and link checks, icon, previews and release notes |
| `windows/` | Windows beta (.NET 8); see [windows/README.md](windows/README.md) |

Tip: `--list` and `--print` let you debug a driver without opening the app.

## Code style

- Follow the [Swift API Design Guidelines](https://www.swift.org/documentation/api-design-guidelines/).
- **No external dependencies**: system frameworks only (AppKit, SwiftUI, IOKit, Combine…).
- Identifiers and new code comments are in English. Every UI text goes through `L("English text")` (see [Translations](#translations)); never put a user-visible literal directly in a view.
- The command-line output (`--print`, `--list`…) stays in English and is **not** localized, so issue reports look the same for everyone.
- Document each driver with a `///` comment that describes the protocol and links its source.
- Parsing functions must be **pure and static** (`static func parse(_:)`) so they can be tested.
- No blocking work on the main thread: HID reads go on the `DeviceManager` queue.
- Builds without warnings (`make build`).

## Translations

The source language is **English**: the English text itself is the key, so a missing translation falls back to readable English.

| Platform | Files | How to use |
|---|---|---|
| macOS | `Resources/{en,es,pt-BR,zh-Hans}.lproj/Localizable.strings` | `L("Measure DPI")`, `L("Configure %@", name)`; arguments are always `%@` (format numbers before passing them) and a literal percent sign in a formatted key is `%%` |
| Windows | `windows/Cheddar.Windows/Strings.resx` + `Strings.{es,pt-BR,zh-Hans}.resx` | `L.T("Measure DPI")`, `L.T("Last checked: {0}", date)` |
| Docs | `README.md`, `README.es.md`, `README.pt-BR.md`, `README.zh-CN.md` (same scheme for `CONTRIBUTING` and `docs/`) | English is the main version; keep the language selector at the top of every file |

When you add or change a UI text:

1. Write the English text in the code with `L(…)` / `L.T(…)`.
2. Add the key to **every** language file (use the English text if you can't translate it; someone else will).
3. Run `make test`: `scripts/check-localization.sh` fails if a key is missing in any language, if placeholders don't match or if it finds literals that bypass `L()`.
4. Check that long translations (Portuguese is usually the longest) fit: the menu card is about 270 pt wide.

To add a **new language**, create `Resources/<code>.lproj/Localizable.strings` with all the keys, add the code to `CFBundleLocalizations` in `Resources/Info.plist` and to `AppLanguage` in `Sources/Cheddar/Core/Localization.swift`, add the `Strings.<code>.resx` file and `SatelliteResourceLanguages` entry on Windows, and add it to `LANGS` in `scripts/check-localization.sh`.

Use natural, technical wording: keep terms such as DPI, polling rate, HID, report, LOD and 2.4 GHz, and translate "receiver" (receptor, 接收器).

## Commits

We use [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):

```
<type>(<optional scope>): <imperative description>
```

| Type | Use |
|---|---|
| `feat` | New feature (e.g. `feat(drivers): add SteelSeries Aerox 3 driver`) |
| `fix` | Bug fix |
| `docs` | Documentation only |
| `refactor` | Code change without behavior change |
| `test` | Tests |
| `build` / `ci` | Build scripts, Makefile or GitHub Actions |
| `chore` | Maintenance |

## Pull requests

1. Fork the repo and create a branch from `main`: `git checkout -b feat/driver-brand-model`.
2. Make your changes, with tests when applicable.
3. Check that `make build` and `make test` pass without warnings.
4. Update `CHANGELOG.md` (*Unreleased* section) and the documentation.
5. Open the PR and fill in the template. If you touched a driver, include the `--print` output on real hardware.
6. Answer the review. PRs are squash-merged.

Keep PRs focused: one driver or one improvement per PR.

## Safety rule: writing configuration

Cheddar is **read-only** by default. A malformed command can leave a mouse misconfigured or, in the worst case, unusable until its firmware is reinstalled.

That's why **every PR that writes configuration to the mouse** (DPI, polling rate, buttons, RGB, LOD, profiles…) requires:

1. 📼 **Capture evidence from the official driver** making exactly that change (Wireshark + USBPcap on Windows, or the WebHID log), attached or linked in the PR.
2. 🖱️ **A test on real hardware**: the change applies, persists as expected and can be reverted. State the model, firmware and VID:PID.
3. 💾 **Backup and restore**: before writing, the driver reads and saves the current configuration, and there is a documented way to restore it.
4. Only capabilities that meet all three points are declared in `capabilities(for:)`.

PRs that don't meet these conditions aren't accepted, even if the code looks correct.

## Capture a protocol

Hardware settings (DPI stages, polling rate, LOD, debounce, angle snapping, ripple, motion sync, sleep, RGB, profiles and buttons stored in the mouse's memory) are enabled model by model with a capture of the official software. In the **Configure…** window, each setting says whether your model has a *"documented protocol, unverified"* (another project described it) or *"no protocol for this model"*.

**How to capture it:**

1. **Web driver (WebHID), if your brand has one** (ATK HUB, Pulsar, VXE, LAMZU…): open it in Chrome, open the developer tools and, in the console, log what gets sent before connecting the mouse:
   ```js
   const s = HIDDevice.prototype.sendReport, f = HIDDevice.prototype.sendFeatureReport;
   HIDDevice.prototype.sendReport = function (id, d) { console.log('OUT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return s.call(this, id, d); };
   HIDDevice.prototype.sendFeatureReport = function (id, d) { console.log('FEAT', id, [...new Uint8Array(d.buffer ?? d)].map(b => b.toString(16).padStart(2, '0')).join(' ')); return f.call(this, id, d); };
   ```
2. **Windows driver:** install [Wireshark](https://www.wireshark.org/) with **USBPcap**, start capturing on the receiver's bus and open the official software. The [Windows beta tester guide](docs/WINDOWS-BETA-TESTING.md#5-optional-advanced-capture-the-protocol-with-wireshark--usbpcap) has the detailed steps.
3. **Make one change at a time** and write it down: for example, DPI 800 → 1600, then polling 1000 → 500 Hz, then back to the original values. Also capture a **read** (open the program without changing anything), because it shows how the current configuration is read.
4. Open a [device issue](https://github.com/Wachitugo/cheddar/issues/new?template=new_device.yml) with the VID:PID (`--list`), the model, the firmware, the ordered list of changes and the `.pcapng` file or the console log.

With that, the setting can be implemented following the [safety rule](#safety-rule-writing-configuration).

## Stable signing and permissions

macOS stores Privacy permissions (*Input Monitoring*, *Accessibility*) tied to the app's **signature**. With an *ad-hoc* signature (`codesign --sign -`), every build has a different signature and macOS treats it as another app: permissions are lost with every version.

To avoid that, Cheddar can be signed with a stable **self-signed** certificate, "Cheddar Self-Signed":

- `scripts/make-signing-cert.sh` creates the certificate (in `signing/`, ignored by git) and explains how to store it as GitHub secrets (`MACOS_CERT_P12`, `MACOS_CERT_PASSWORD`).
- CI imports it into a temporary keychain and signs with it when the secrets exist; otherwise it signs *ad-hoc*.
- Locally, `scripts/sign.sh` (used by `make build`, `make dist` and `make dmg`) uses the identity in `CODESIGN_IDENTITY` or, if it exists in your keychain, "Cheddar Self-Signed". `CODESIGN_IDENTITY=-` forces ad-hoc.

It doesn't replace an Apple Developer ID: Gatekeeper still asks you to **Open** the app the first time. It only keeps the app's identity stable across versions.

### Publishing a release

1. Bump the version (`Resources/Info.plist`, `windows/Directory.Build.props`, `windows/installer/Cheddar.iss`) and move *Unreleased* in `CHANGELOG.md` to the new version.
2. Push a `vX.Y.Z` tag. The **Build** (macOS) and **Windows (beta)** workflows publish their files to the same release.
3. **Plan B** — if the macOS job is cancelled because GitHub has no macOS runner available (*"The job was not acquired by Runner"*), publish the macOS files from a Mac that has the "Cheddar Self-Signed" certificate:

   ```bash
   make release-local TAG=vX.Y.Z ARGS=--dry-run   # build and verify only
   make release-local TAG=vX.Y.Z                  # build, verify and upload Cheddar.dmg + Cheddar-macOS.zip
   ```

   It builds the tag's exact source in a temporary worktree, runs the same checks as CI, refuses to publish an *ad-hoc* build and asks before uploading. Both workflows can also be re-run by hand (*Actions → Run workflow*).

---

Questions? Open a [discussion](https://github.com/Wachitugo/cheddar/discussions). Thanks for contributing! 🧀
