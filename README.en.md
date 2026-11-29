# WeiMirror Studio

**2.0.1** is a local Windows mirroring workspace for Android, iPhone and iPad, with Simplified Chinese / English and Windows 10, Windows 11, Material 3 and Liquid Glass themes.

[简体中文](README.md) · [Download 2.0.1](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1) · [Build instructions](BUILD.md) · [Report an issue](https://github.com/TripleNova/WeiMirror/issues)

![Windows 11 workspace](docs/assets/windows11-light.png)

## Downloads

| Windows architecture | Installer | Portable |
| --- | --- | --- |
| x64 — most Intel / AMD computers | [WeiMirror_setup_x64.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_x64.exe) | [WeiMirror_portable_x64.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_x64.zip) |
| x86 — 32-bit | [WeiMirror_setup_x86.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_x86.exe) | [WeiMirror_portable_x86.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_x86.zip) |
| ARM64 | [WeiMirror_setup_arm.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_arm.exe) | [WeiMirror_portable_arm.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_arm.zip) |

[Complete build source](https://github.com/TripleNova/WeiMirror/archive/refs/tags/v2.0.1.zip) · [SHA-256 checksums](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1) · [Validation and limitations](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1)

Receiver audio queue changes have automated coverage, but **phone-to-headphone latency has not been measured on physical devices**. The default 20 ms buffer is a receiver target, not an end-to-end latency claim.

## A workspace for both platforms

- **Android:** official scrcpy 5.0.1 and ADB, with USB, wireless debugging pairing and connection, audio/video forwarding, keyboard and mouse control, MKV recording, screenshots, screen-off, stay-awake, always-on-top and view-only options.
- **Apple:** USB and AirPlay through a separate x64 worker, with preview, pinning, full screen, screenshots, saved window layout and reconnection to the same USB device.
- **Media:** Android video/audio bit rates, codec, maximum dimension, frame rate and buffering controls. Apple receiver audio buffering and negotiated resolution limits are configurable; Apple devices choose their encoding bit rates.

The interface has five destinations: Workspace, Audio & video, Appearance, Components, and Tools & about. Media rendering remains in a separate preview window, outside WebView2.

## Appearance

On first launch, WeiMirror selects the Windows 10 or Windows 11 appearance for your system. Select any theme in Appearance to keep it across launches. Light and dark mode can follow the system independently.

Windows 10 uses squared controls and underlined tabs. Windows 11 uses softly tinted surfaces and compact rounded controls. Material 3 uses tonal surfaces, and Liquid Glass uses frosted panels with edge highlights. All four use the official Material Color Utilities 0.4.0 HCT palette, with 12 seed presets, custom color, image extraction and desktop wallpaper extraction.

![Liquid Glass dark workspace](docs/assets/glass-dark.png)

![Windows 10 workspace](docs/assets/windows10-light.png)

Light, dark and system color modes are supported. Background animation pauses when minimized and respects reduced-motion preferences. Original SVG and multi-size icon generation sources are in `branding/`.

## Requirements

| Package | Application / scrcpy | Apple components | Runtime |
| --- | --- | --- | --- |
| x64 | Native x64 | Separate x64 worker | Windows 10/11, .NET Framework 4.8 |
| x86 | Native x86 | Available only on 64-bit Windows | Windows 10/11, .NET Framework 4.8 |
| arm | Native ARM64 | x64 worker on Windows 11; USB drivers require testing | Windows 11 ARM64, .NET Framework 4.8.1 |

Microsoft Edge WebView2 Runtime is required. Installers contain Microsoft's signed Evergreen bootstrapper and use it if the runtime is missing; portable archives contain the same bootstrapper. Initial runtime installation requires network access.

The application, WebView2 loader and scrcpy match the selected architecture. The official packages use x86 ADB on all three architectures, relying on Windows compatibility support on x64 and ARM64.

Android audio forwarding requires Android 11 or later and device-side debugging authorization. In Components, choose a download folder and select Auto, GitHub (the official ZIP, about 323 MiB), or GitCode (7z) for iPhoneMirror v1.8.3. You can also import the official ZIP or mirror 7z, or select an existing component directory. Apple mode is unavailable on pure 32-bit Windows.

Installers use per-user storage in `%LOCALAPPDATA%\WeiMirror`. Portable builds contain `portable.flag` and keep settings, WebView2 data, Apple component caches and worker copies in their local `data/` directory. ADB authorization is managed by ADB and Android.

## Repository map

| Location | Purpose |
| --- | --- |
| `ui/` | Embedded themes, translations and official color modules |
| `StudioForm.cs`, `StudioSettings.cs` | Native bridge, sessions and settings |
| `AndroidReceiver.cs`, `EngineWorker.cs` | Android controls and Apple worker |
| `native/` | Buildable Apple Core, audio and protocol tests |
| `packaging/` | Pinned dependency restore, Inno Setup and user agreements |
| `branding/` | Original icon sources and generator |
| `tests/` | UI, receiver, argument, worker and native preview checks |
| `docs/` | Quick start, validation record and screenshots |

Build products and caches stay outside source control. See [BUILD.md](BUILD.md), [CHANGELOG.md](CHANGELOG.md) and [CONTRIBUTING.md](CONTRIBUTING.md). Earlier release history is preserved.

## License and verification

WeiMirror and the modified Apple Core are GPL-3.0-only. Bundled components retain their own licenses; see [NOTICE.txt](NOTICE.txt), [component sources](packaging/Third-Party-Sources.txt) and [native source provenance](native/SOURCE.md). The complete build source can also be exported from the application.

Physical Android/iOS devices, native ARM64 execution, USB drivers and end-to-end media latency require hardware validation. Successful builds and automated checks do not establish these results. Android, Apple, AirPlay and Microsoft names belong to their respective owners; this is an independent project.
