# 贡献与反馈 / Contributing

请先阅读 [README](README.md)、[构建说明](BUILD.md) 和 [验证边界](docs/VALIDATION-2.0.md)。源码以 GPL-3.0-only 提供；提交修改时保留原组件版权和许可。

## 报告问题

使用仓库的问题模板，说明版本、Windows 架构、手机型号与系统、Apple / Android、USB / 无线、音频输出设备和复现步骤。音频延迟请区分「声音相对手机操作慢」与「声音落后于电脑画面」，并附上音频缓冲设置及估计或测量方法。

软件工具页可导出日志。提交前检查日志中的设备标识、IP 地址和本地路径，按需遮盖；不需要提供账号密码、设备信任文件或 ADB 私钥。

## 修改代码

1. 从当前主分支创建功能分支，保持一次修改围绕一个问题。
2. 按 [BUILD.md](BUILD.md) 恢复固定依赖并构建。
3. 运行与修改有关的检查。音频和视频队列修改运行原生音频与协议检查；桌面桥接修改检查实际 WebView2 和工作进程；安装脚本修改验证安装及卸载。
4. 同步中文和英文界面字符串，更新必要的文档和修改记录。
5. Pull request 说明触发条件、修改后的行为、验证结果和仍未验证的硬件场景。

不要提交 `work/`、`bin/`、编译缓存、用户数据、下载的完整运行时或生成的安装包。成品通过 GitHub Releases 分发。新增第三方源码或依赖需记录来源、版本、SHA-256 和许可。

## English

Read the build guide and validation limits before changing the project. Report the app version, Windows architecture, phone/OS, connection mode, audio output, reproduction steps and buffer settings. Distinguish delay relative to the phone from audio lag behind the computer's video. Review exported logs for device IDs, IPs and local paths before sharing; never attach credentials or private ADB keys.

Keep changes focused, run relevant checks, maintain both UI languages and describe hardware scenarios that were not tested. Preserve GPL and component notices. Keep build products and user data out of Git; release binaries belong in GitHub Releases.
