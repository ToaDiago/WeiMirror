WeiMirror Studio 2.0.1 / 微映投屏工作台

简体中文
请完整解压 portable ZIP，在解压目录运行 WeiMirror.exe，保留 scrcpy、engine 和 DLL 文件。
portable.flag 表示偏好、日志和 WebView2 用户数据保存在当前目录的 data 子目录。
如缺少 WebView2 Runtime，请运行随附的微软官方 MicrosoftEdgeWebview2Setup.exe（需要网络），然后重开微映。
x64 / x86 需要 .NET Framework 4.8；ARM64 需要 Windows 11 与 .NET Framework 4.8.1。
Android 组件已包含。USB 调试需在设备上授权，音频转发需要 Android 11+。
Apple 组件在「组件」中下载/导入，要求 64 位 Windows。ARM64 的 x64 Apple 工作进程及 USB 驱动仍需实机验证。
音视频码率设置适用于 Android；Apple 编码码率由设备决定，分辨率仅为协商上限。
初次启动按 Windows 版本选择外观。在「外观与配色」中手动选择后，下次启动会恢复所选主题。源代码与第三方来源见源码归档及 licenses 目录。
用户协议见 User-Agreement.zh-CN.txt，开源许可见 LICENSE.txt。

English
Extract the entire portable ZIP and launch WeiMirror.exe. Keep scrcpy, engine and the DLLs alongside it.
portable.flag stores preferences, logs and WebView2 user data in the local data folder.
If WebView2 Runtime is missing, run the included Microsoft-signed MicrosoftEdgeWebview2Setup.exe (internet required), then reopen the app.
x64 / x86 require .NET Framework 4.8. ARM64 requires Windows 11 and .NET Framework 4.8.1.
Android components are included. Authorize USB debugging on the device. Audio requires Android 11+.
Prepare/import Apple components in Components. They require 64-bit Windows; the x64 Apple worker and USB drivers on ARM64 need hardware testing.
Encoding bit-rate controls apply to Android. Apple devices choose their encoding bit rates; requested resolution is a negotiation limit.
On first launch the app matches the Windows version. A theme selected manually in Appearance is saved for the next launch. Source and component origins are in the source archive and licenses directory.
See User-Agreement.en.txt and LICENSE.txt for terms and licensing.

https://github.com/TripleNova/WeiMirror
