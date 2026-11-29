# 构建 WeiMirror Studio 2.0 Preview 1

## 依赖

- Windows x64 构建机、PowerShell 7、.NET Framework 4.8 桌面程序集。
- Visual Studio 2022/2026 C++ Build Tools，包含 CMake、Ninja 与 Windows SDK。
- 固定版本的 scrcpy 5.0.1（win32 / win64 / winarm64）、Microsoft.Web.WebView2 SDK 1.0.4370.26 和 7-Zip 26.06 的独立解压工具 `7zr.exe`。
- 安装包使用 Inno Setup 7.1.1。产品运行时依赖系统 WebView2 Runtime，安装包内含微软签名的 Evergreen 引导程序。

`packaging/Restore-Dependencies.ps1` 从官方 GitHub/NuGet 地址下载依赖，并校验固定 SHA-256。色彩工具的浏览器源码已包含在 `ui/vendor/material/` 中，无需在构建时安装 npm 包。第一次恢复依赖需要网络。

构建缓存还会下载约 323 MiB 的官方 iPhoneMirror v1.8.3 ZIP，用于生成 GitCode 镜像的组件校验清单。成品只内嵌清单，用户可以独立从所选来源下载组件。

## 应用构建

从项目根目录运行：

```powershell
./packaging/Restore-Dependencies.ps1
./build.ps1 -OutputDirectory ./work/build -Architecture x64
# 在 PowerShell 中以数组传入多个架构：
./build.ps1 -OutputDirectory ./work/build-all -Architecture @('x64','x86','arm')
# 未注册的便携工具链可指定根目录：
./build.ps1 -VisualStudioRoot 'D:\BuildTools' -OutputDirectory ./work/build
```

单架构直接写入目标目录；多架构分别写入 x64 / x86 / arm 子目录。输出包含主程序、WebView2 SDK DLL、对应架构的 loader 与 scrcpy、`7zip/7zr.exe` 和 `engine/WeiMirror.Engine.exe`。请保留完整目录，不能仅分发主 EXE。源码 ZIP 也嵌在主程序中，可在工具页导出。

## Inno Setup 与便携版

```powershell
./packaging/Build-Release.ps1 -VisualStudioRoot 'D:\BuildTools' -OutputDirectory ./work/release
```

此脚本恢复固定依赖，在工作目录准备 Inno 编译器，并核验 Microsoft WebView2 引导程序的签名。随后生成：

- `WeiMirror_setup_x64.exe`、`WeiMirror_setup_x86.exe`、`WeiMirror_setup_arm.exe`。
- `WeiMirror_portable_x64.zip`、`WeiMirror_portable_x86.zip`、`WeiMirror_portable_arm.zip`。
- `WeiMirror.Source.zip`、图标 PNG/SVG 与 `SHA256SUMS.txt`。

Inno x64 包使用 x64 安装引导程序；x86 包使用 x86 引导程序。Inno 当前只提供 x86/x64 引导程序，因此 ARM 包使用可在 Windows ARM64 上运行的 x86 安装引导程序，内部应用、WebView2 loader 与 scrcpy 均为原生 ARM64。ARM 包要求 Windows 11 和 .NET Framework 4.8.1。Apple 工作进程仍为 x64，依靠 Windows 11 的仿真能力；这不能保证 ARM64 上的 USB 驱动兼容。

三种官方 scrcpy 包中的 ADB 都是 x86；未将 ADB 宣称为原生 ARM64。最终包校验分别检查主程序、loader、scrcpy、ADB 与 Apple worker 的 PE 架构。

安装向导提供英文、简体中文和对应用户协议。安装选择的语言用于首次启动，已有用户偏好优先。安装版使用用户目录，无需管理员权限；USB 驱动准备仍按组件自身要求处理。便携版以 `portable.flag` 启用当前目录的 `data/` 存储；ADB 授权仍由 Android/ADB 管理。

## UI / UX 结构

`StudioForm.cs` 承载离线 WebView2 界面，`ui/index.html`、`styles.css`、`app.js` 管理导航、设计令牌、双语与状态呈现。所有 UI 资源内嵌，不从远程网站加载界面脚本。桥接仅接受本地应用源的白名单动作；原生操作按顺序执行，避免切换模式、停止及轮询相互交错。

界面设计分为投屏工作台、音视频、外观与配色、组件、工具与关于。M3 与液态玻璃共享官方 HCT 生成的配色；玻璃的背景模糊/折射层位于文字下方。流体背景在最小化、关闭动效或系统减少动态效果时暂停。

`StudioSettings.cs` 校验并原子保存新偏好；首次可读取旧版接收名称和音频等设置。`AndroidReceiver.cs` 将参数传给打包的 scrcpy，采用 Windows 参数引用规则，支持无线配对、录制和截图。录制文件已存在时生成新的时间戳名称，避免覆盖上一次录制。

`EngineClient` 通过继承的匿名 stdin/stdout 管道控制独立 x64 `EngineWorkerProgram`。Apple 工作进程在不可变、按哈希标识的缓存中加载修改后的 Core，原组件目录保留原文件。原生渲染器直接关联 UI 的预览 HWND；视频帧不经过 JSON 或 WebView2。进程退出、停止、设备断开及同一 USB 设备重连都在此控制层处理。

## 音视频行为与限制

Android 支持视频/音频码率、编码、帧率及缓冲参数；默认 H.264、Opus、8 Mbps、128 kbps、20 ms 音频缓冲、10 ms 输出缓冲、0 ms 额外视频缓冲。分辨率使用 scrcpy 最长边限制，保留设备比例。音频转发需要 Android 11+。

Apple 的编码码率由发送端设备决定，界面会禁用相应码率项。USB 自定义尺寸同时传给实际 QuickTime 协商字段和预览限制；自动模式使用适应设备的原生协商路径。AirPlay 使用现有 SDK 的宽、高、帧率能力接口，自定义请求限制为偶数 320–7680 × 240–4320、15–60 fps。最终尺寸和帧率由设备决定。

Core 的 `WEIMIRROR_AUDIO_BUFFER_MS` 在工作进程内传递，范围 5–200 ms；基础高水位至少保留 USB 60 ms、AirPlay 100 ms，并随自选缓冲和大音频包增大。积压追赶和短包即时提交沿用 1.5.1 修正。日志记录播放队列、端点 padding、驱动报告的延迟和欠载情况。这些是接收端观测值，不是从手机到耳机的延迟测量。

无线已解码视频队列直接展示最新帧，避免额外保留两帧；H.264 解码前的引用依赖顺序仍保留。UI 与 Apple 引擎分离，减少界面绘制对接收线程的影响。

## 验证

```powershell
./native/build.ps1 -VisualStudioRoot 'D:\BuildTools' -RunTests -RunProtocolTests
# 构建真正生产渲染器的跨进程 HWND 探针：
./native/build.ps1 -VisualStudioRoot 'D:\BuildTools' -BuildPreviewProbe
```

`tests/StudioUiQA.mjs` 使用 Playwright 检查双语、主题、配色、适配和动态效果。运行时需要可用的 Chromium；可用环境变量 `PLAYWRIGHT_MODULE` 指向已安装 Playwright 的模块 URL，`CHROME_PATH` 指定浏览器。

`StudioLogicQA.cs` 检查实际 scrcpy 参数、边界与 Windows 引用规则；`EngineWorkerQA.cs` 检查真实 x64 Core 初始化及匿名管道消息、错误恢复、停止和关闭。`StudioNativeQA.cs` 在离屏窗口检查真正 WebView2 外壳、语言/主题切换与持久化，并可传入生产 D3D11 探针验证跨进程渲染窗口。

`tests/Compile.ps1` 支持 `-Platform X64` / `X86` 编译这些测试，测试入口需要的 .NET 引用可用 `-ExtraRefs` 指定。`RunReceiverQA.ps1` 保留模拟设备集成检查；GUI 测试应在独立桌面或离屏运行，避免干扰当前桌面。

ARM64 原生应用、真实 Android / iOS 硬件、USB 驱动和端到端延迟需要另行实测；自动检查与安装包成功不代表这些项目通过。
