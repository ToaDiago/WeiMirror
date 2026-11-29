# WeiMirror 2.0 验证记录 / Validation

本页保留 2.0 预发布基线的验证记录。正式版复测结果见对应 GitHub Release。

记录日期：2026-11-29（Asia/Shanghai）。环境：Windows x64、.NET Framework 桌面运行时、实际 WebView2 Runtime、Chrome/Playwright、MSVC 19.44。成品为 `v2.0.0-preview.1`；本表区分自动检查和硬件实测。

| 检查 | 结果 | 覆盖范围 |
| --- | --- | --- |
| 浏览器 UI | 66 项通过 | 五个页面、双语、M3/玻璃、明暗、响应式、选色、设备授权呈现、减少动效与纯 32 位能力门禁 |
| 实际桌面 WebView2 | x64 / x86 各 9 项通过 | 本地内嵌界面、来源限制、主题、英文及已有状态翻译、偏好保存、无效命令处理、真实 D3D11 渲染器跨进程 HWND |
| Android 参数及设置逻辑 | x64 / x86 各 19 项通过 | 真实 scrcpy 参数、码率/缓冲/尺寸边界、地址校验和 Windows 参数引用 |
| 真实 Apple 工作进程 | x64 / x86 父进程各 9 项通过 | 缓存 Core、ABI 18 初始化、管道、非法/过大消息恢复、停止、释放及退出 |
| 模拟接收器集成 | 46 项通过 | 会话生命周期、尺寸协商传递、默认路径、无线配置和释放；使用显式测试 ABI，不是手机实测 |
| 原生音频队列 | 27 项通过 | 包尺寸/采样率变化、稳态 PCM、队列上界、积压一次追赶和计数一致性 |
| 原生协议 | 通过 | 上游协议检查及无线已解码最新帧出队回归 |
| 安装 / 卸载 | x64 / x86 通过 | 静默安装到隔离工作目录、实际文件哈希、双语协议、首次语言和卸载；不覆盖已有安装 |
| 源码归档 | 独立构建通过 | 从发布源码 ZIP 解压到新目录，使用指定工具链与已恢复的官方依赖重建 |
| 架构与包内容 | 静态校验 | x64 / x86 / ARM64 主程序、WebView2 loader、scrcpy，以及独立 x64 Apple worker；便携标志、许可证和协议 |

## 尚未验证的项目

- 没有连接真实 Android、iPhone 或 iPad，未测得 USB / AirPlay / Android 的端到端音视频延迟、画质或持续投屏稳定性。
- 此环境未提供可用默认音频输出端点；真实 WASAPI 输出探测返回 `0x80070490`。音频队列单元测试通过，不能据此声称音频已经低于 400 ms 或 20 ms。
- 没有 ARM64 主机，ARM64 成品只完成编译和 PE / 包内容检查；ARM64 上 x64 Apple worker 和 USB 驱动未实测。
- 自定义分辨率已验证请求传递；手机最终接受的尺寸、帧率及编码支持仍由设备决定。

## 行为说明

Apple 发送设备决定音视频编码码率，软件禁用这些控件并说明原因。Android 的码率通过官方 scrcpy 参数生效。默认 20 ms 音频缓冲、10 ms Android 输出缓冲和 0 ms 额外视频缓冲均为接收端配置，**不构成总延迟承诺**。

Inno 当前提供 x86/x64 安装引导程序；ARM 安装包采用能在 Windows ARM64 运行的 x86 引导程序，内部应用、WebView2 loader 与 scrcpy 均为 ARM64。三种官方包中的 ADB 都是 x86；Apple worker 固定 x64，纯 32 位 Windows 禁用 Apple 模式。

## English

Automated checks cover UI, native WebView2 on x64/x86, argument validation, the real x64 Apple worker, mocked receiver ABI, audio queue policy, native protocol, installation/uninstallation and a fresh source build. The production D3D11 renderer was initialized against a window owned by the UI process.

No physical phone or ARM64 host was available. The environment had no default audio endpoint (`0x80070490`), so there is no measured phone-to-headphone latency or hardware playback result. Queue metrics are receiver observations, not end-to-end measurements. Native ARM64 payloads were compiled and inspected, but not executed. Apple devices control encoding bit rates; their acceptance of negotiated dimensions still requires hardware testing.
