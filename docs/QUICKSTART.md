# WeiMirror 2.0 快速开始

## 选择包

大多数 Intel / AMD Windows 电脑使用 x64。32 位 Windows 使用 x86；ARM 电脑使用 arm（ARM64，Windows 11）。[下载页](https://github.com/ToaDiago/WeiMirror/releases/tag/v2.0.0-preview.1) 提供安装版和便携版。

安装版运行 `WeiMirror_setup_*.exe`，选择中文或 English 并阅读用户协议。安装无需管理员权限。便携版完整解压 ZIP，运行 `WeiMirror.exe`，保留同目录的 DLL、scrcpy 和 engine 文件夹。便携数据位于 `data/`。

界面依赖 WebView2。系统缺少时，安装版使用自带微软引导程序准备；便携版可手动运行同目录 `MicrosoftEdgeWebview2Setup.exe`。首次安装运行时需要网络。ARM64 还需要 .NET Framework 4.8.1，其他架构需要 4.8。

## Android

1. 在工作台选择 Android。
2. 手机启用开发者选项和 USB 调试，使用数据线连接，并在手机上允许这台电脑调试。
3. 点击刷新，选择已授权设备并开始投屏。音频转发需要 Android 11 或更新版本。
4. 无线连接：在手机启用「无线调试」，将配对地址和六位码填入配对区；配对后填写实际连接地址，再连接。配对端口与连接端口可能不同。

音视频页支持码率、H.264/H.265/AV1（以设备编码支持为准）、帧率、分辨率最长边限制及缓冲。录屏使用 MKV；勾选录制后选择输出路径，已存在的录制文件会生成新的名称。更改参数通常在下一次连接生效。

## iPhone / iPad

1. 在组件页下载准备、导入官方 ZIP 或选择已有 iPhoneMirror v1.8.3 目录。首次下载约 323 MiB。
2. USB：解锁手机，连接数据线并按提示信任电脑；刷新设备列表并开始。
3. AirPlay：电脑和手机处于可互通的网络，选择 AirPlay 无线并启动接收；在手机「屏幕镜像」选择 WeiMirror 接收名称。
4. 预览窗口可置顶、全屏、截图。USB 断开后保留预览，重新接入同一设备会尝试恢复；停止会取消重连。

Apple 编码码率由发送设备决定，相关码率控件会禁用；音频接收缓冲和尺寸协商上限可调。纯 32 位 Windows 不支持 Apple。ARM64 的 Apple 引擎使用 x64 工作进程，驱动兼容性尚未实机验证。

## 外观与配色

外观页可切换 Material 3 / Liquid Glass、浅色 / 深色 / 跟随系统，选择预设或自选主色。图片取色和桌面壁纸取色生成 HCT 色系，同样应用于两种主题。关闭动效会暂停背景动画；系统减少动态效果的设置也会生效。

## 排查声音延迟

默认是 20 ms 接收缓冲、Android 10 ms 输出缓冲和 0 ms 额外视频缓冲。它们不代表手机到耳机的总延迟。先用有线耳机和默认低延迟设置测试；若声音断续，逐步增大缓冲。

在工具页导出诊断日志，记录手机型号、连接方式、音频输出、设置，以及声音相对手机操作或电脑画面的延迟。日志中的 `playback_queue_ms`、`endpoint_padding_ms` 和驱动延迟只描述接收端，可用于区分软件排队与发送设备或系统输出的延迟。

本版没有真实手机端到端延迟测量结果。请参阅 [验证记录](VALIDATION-2.0.md) 和 [问题反馈](https://github.com/ToaDiago/WeiMirror/issues)。
