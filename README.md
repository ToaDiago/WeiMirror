# 微映 WeiMirror Studio

**2.0.1 正式版** 是 Windows 上面向 Android、iPhone 和 iPad 的本地投屏工作台，提供简体中文与 English，以及 Windows 10、Windows 11、Material 3 和液态玻璃四种外观。

[English](README.en.md) · [下载 2.0.1](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1) · [快速开始](docs/QUICKSTART.md) · [问题反馈](https://github.com/TripleNova/WeiMirror/issues)

![Windows 11 投屏工作台](docs/assets/windows11-light.png)

## 下载

| Windows 架构 | Inno Setup 安装版 | 解压即用便携版 |
| --- | --- | --- |
| x64（大多数 Intel / AMD 电脑） | [WeiMirror_setup_x64.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_x64.exe) | [WeiMirror_portable_x64.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_x64.zip) |
| x86（32 位） | [WeiMirror_setup_x86.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_x86.exe) | [WeiMirror_portable_x86.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_x86.zip) |
| ARM64 | [WeiMirror_setup_arm.exe](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_setup_arm.exe) | [WeiMirror_portable_arm.zip](https://github.com/TripleNova/WeiMirror/releases/download/v2.0.1/WeiMirror_portable_arm.zip) |

[完整构建源码](https://github.com/TripleNova/WeiMirror/archive/refs/tags/v2.0.1.zip) · [SHA-256 校验清单](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1) · [本版验证记录与限制](https://github.com/TripleNova/WeiMirror/releases/tag/v2.0.1)

音视频缓冲策略已经修改并经过队列测试，**尚未测得真实手机到有线耳机的端到端延迟**。请勿将界面里的 20 ms 缓冲理解为总延迟。

## 工作台

左侧导航包含投屏工作台、音视频、外观与配色、组件、工具与关于。工作台直接切换 Apple / Android 与 USB / 无线连接；画面保留独立窗口，避免复杂界面绘制阻塞音视频接收。

- **Android**：集成官方 scrcpy 5.0.1 和 ADB。支持 USB、无线调试配对/连接、音视频转发、键鼠控制、MKV 录制、截图、熄屏、保持唤醒、窗口置顶及只读模式。
- **Apple**：USB 与 AirPlay 使用独立 x64 工作进程。支持预览、置顶、全屏、截图、跟随比例、窗口位置保存和同一 USB 设备断线重连。
- **音视频**：Android 可以设置视频/音频码率、编码、分辨率最长边、帧率与额外缓冲；Apple 可以设置接收端音频缓冲及协商分辨率上限，发送端编码码率由设备决定。

实际尺寸、帧率和延迟仍取决于设备、编码器、驱动及网络。缓冲值不是端到端延迟保证。

## 界面外观

首次启动时，微映按 Windows 版本选择 Windows 10 或 Windows 11 外观。在「外观与配色」手动点选任意主题后，每次启动都会恢复该选择。明暗模式可以独立跟随系统。

Windows 10 使用平直边角和下划线选项卡，Windows 11 使用云母质感底色和小圆角控件。Material 3 使用色调表面，液态玻璃使用磨砂面板和边缘高光。四种外观共用 Google 官方 Material Color Utilities 0.4.0 的 HCT 配色，可选择 12 组种子预设、自选色、图片取色或桌面壁纸取色。

支持浅色、深色、跟随系统、减少动效与高对比度环境；最小化时暂停背景动效。品牌图标的 SVG 源文件及多尺寸 ICO 生成脚本在 `branding/`。

![液态玻璃深色界面](docs/assets/glass-dark.png)

![Windows 10 投屏工作台](docs/assets/windows10-light.png)

## 系统与架构

| 包 | 桌面应用 / scrcpy | Apple 组件 | 运行时 |
| --- | --- | --- | --- |
| x64 | x64 | 独立 x64 工作进程 | Windows 10/11、.NET Framework 4.8 |
| x86 | x86 | 仅在 64 位 Windows 上可用 | Windows 10/11、.NET Framework 4.8 |
| arm | 原生 ARM64 | Windows 11 的 x64 工作进程；USB 驱动须实测 | Windows 11 ARM64、.NET Framework 4.8.1 |

界面需要 Microsoft Edge WebView2 Runtime。安装包会在缺少时使用微软签名的引导程序准备运行时；便携包提供同一引导程序。首次安装运行时需要网络。scrcpy 的三种架构包分别来自官方发布，非改名模拟架构。

应用、WebView2 loader 和 scrcpy 分别匹配所选架构；官方包中的 ADB 均为 x86，在 x64 / ARM64 上使用系统兼容能力。

Apple 其他组件来自 iPhoneMirror v1.8.3。可以在「组件」页更改下载目录，并选择自动、GitHub（官方 ZIP，约 323 MiB）或 GitCode（7z）。也可以导入官方 ZIP、镜像 7z 或选择现有目录。纯 32 位 Windows 的 Apple 模式不可用。Android 音频转发要求 Android 11+，USB 调试必须在设备端授权。

## 构建与安装包

构建依赖、工作进程协议、测试及打包命令见 [BUILD.md](BUILD.md)。Inno Setup 生成 `WeiMirror_setup_x64.exe`、`WeiMirror_setup_x86.exe`、`WeiMirror_setup_arm.exe`；对应便携版为 `WeiMirror_portable_*.zip`。

安装版偏好与日志保存在 `%LOCALAPPDATA%\WeiMirror`；带 `portable.flag` 的便携版将设置、WebView2 数据、Apple 组件缓存与工作副本保存在当前目录的 `data/`。ADB 自身的设备授权由 ADB 与 Android 系统管理。

用户协议在 `packaging/User-Agreement.zh-CN.txt` 与 `User-Agreement.en.txt`，并包含在安装向导、便携包和软件内。完整源码归档也嵌入软件，可在工具页导出。

## 验证边界

界面布局、双语、配色、参数构造、队列策略、协议、工作进程及打包可通过自动检查。真实 Android / iOS 设备的编码支持、USB 驱动、ARM64 硬件及实际端到端音视频延迟仍需实机验证。Preview 不代表这些场景已经实测通过。

## 仓库导航

| 位置 | 内容 |
| --- | --- |
| `ui/` | 内嵌工作台界面、双语字典及官方配色模块 |
| `StudioForm.cs` / `StudioSettings.cs` | 桌面桥接、会话和偏好 |
| `AndroidReceiver.cs` / `EngineWorker.cs` | Android 控制及独立 Apple 工作进程 |
| `native/` | 可构建 Apple Core、音频队列和协议测试 |
| `packaging/` | 固定依赖恢复、Inno 脚本和中英用户协议 |
| `branding/` | 原创图标 SVG、PNG 及 ICO 生成脚本 |
| `tests/` | UI、接收器、参数、工作进程及原生窗口检查 |
| `docs/` | 快速开始、本版验证记录和界面截图 |
| `.github/ISSUE_TEMPLATE/` | 问题和功能建议模板 |

构建缓存和二进制成品不进入源码目录；安装包保存在 GitHub Releases。开发说明见 [BUILD.md](BUILD.md)，修改记录见 [CHANGELOG.md](CHANGELOG.md)，贡献说明见 [CONTRIBUTING.md](CONTRIBUTING.md)。早期 WeiMirror 的提交历史保留，原发布位于 [TripleNova/WeiMirror](https://github.com/TripleNova/WeiMirror/releases)。

## 来源与许可

WeiMirror 与修改后的 Apple Core 按 GPL-3.0-only 提供。scrcpy 与 Material Color Utilities 等组件保留自身许可证。完整来源、固定版本和设计参考见 `NOTICE.txt`、`packaging/Third-Party-Sources.txt` 及 `native/SOURCE.md`。

Android、Apple、AirPlay、Microsoft 等商标属于各自权利人；微映是独立项目。
