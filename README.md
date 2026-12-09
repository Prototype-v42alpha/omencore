<div align="center">

<img src="docs/screenshots/githublogo.png" alt="OmenCore" width="520" />

# OmenCore

### 面向 HP OMEN 和 Victus 游戏笔记本的轻量级本地控制工具

[![官网](https://img.shields.io/badge/omencore.info-Visit-0aa1dd.svg?style=for-the-badge)](https://omencore.info)
[![版本](https://img.shields.io/badge/version-5.0.4-red.svg?style=for-the-badge)](docs/CHANGELOG_v5.0.4.md)
[![开源协议](https://img.shields.io/badge/license-MIT-green.svg?style=for-the-badge)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8.0-purple.svg?style=for-the-badge)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2.svg?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/9WhJdabGk8)

**[下载](https://github.com/theantipopau/omencore/releases/latest)** ·
**[更新内容](docs/CHANGELOG_v5.0.4.md)** ·
**[安装指南](INSTALL.md)** ·
**[Discord](https://discord.gg/9WhJdabGk8)**

</div>

---

> [!NOTE]
> **Fork 说明**
>
> 感谢上游项目 [theantipopau/omencore](https://github.com/theantipopau/omencore) 的 v5.0.4（MIT 协议）。[Prototype-v42alpha/omencore](https://github.com/Prototype-v42alpha/omencore) 是基于该版本公开维护的 Fork。原版英文文档见 [README.en.md](README.en.md)。
>
> - **完整简体中文 UI 汉化（3,054 键）**。覆盖全部页面、弹窗、托盘菜单与诊断视图。
> - **修复 `OMEN 17-ck0`（主板 `88FE`）温控与风扇误降速**。优先采用 `OmenCore.HardwareWorker`（LibreHardwareMonitor）读取的真实 CPU 温度，加固瞬时超时的保底机制，防止热保护被误解除，避免满载时因采信失真的 WMI 低温读数（47–64°C）而骤降风扇转速。
> - **修复 `WmiPrvSE (wmiprov.dll)` 内存泄漏与 WMI 循环报错**。消除启动时重复构造 5 个 `HpWmiBios` 实例的问题，缓存 `UseLegacyWmi`，补齐 WMI/CIM 对象的 `Dispose()` 调用和枚举排空。修复电池 `0x80041032` 和 `HPBIOS_BIOSSettingInterface` `0x80041010` 报错。游戏配置数量为 `0` 时跳过 `Win32_ProcessStartTrace/StopTrace` 订阅。
> - **Fork 更新保护**。默认禁用从上游 `theantipopau/omencore` 自动下载并覆盖安装，保留安全提醒，保护本地自定义构建。

OmenCore 是一款免费、开源的工具，可以替代 OMEN Gaming Hub 的常用功能，包括风扇控制、性能模式、GPU Power Boost、键盘灯效、硬件监控、游戏内悬浮窗和 HP 后台软件清理。

无需账号，无广告，无云端遥测（[详情](docs/TELEMETRY.md)），也无需安装 OMEN Gaming Hub。它通过 HP 的 WMI BIOS 接口和嵌入式控制器（经由 PawnIO）直接与笔记本通信。在 Linux 上，它通过 `hp-wmi` 和 sysfs 与硬件通信。

![OmenCore 主窗口，显示侧边导航栏、快捷性能配置以及实时 CPU、GPU 和系统数据](docs/screenshots/main-window.png)

<details>
<summary>更多截图</summary>

![OmenCore CPU/GPU 调校页面，显示 AMD 功耗限制滑块和降压控件](docs/screenshots/tuning-window.png)

</details>

## 更新内容

上游 **5.0.4**（2026-12-01）是一个修复版本。可在应用内点击标题栏的更新按钮或按 F5 更新，现有设置会保留。涉及硬件的改动在发布说明中标记为等待设备用户确认。

- 切换性能模式时，键盘灯光不再变回“Omen 红”。
- 风扇安全保护得到改进。风扇曲线不再请求固件无法维持的低于 1800 RPM 的转速。如果笔记本温度偏高时有风扇停转，风扇会切换至全速。
- 屏幕关闭时停止轮询 NVIDIA GPU，修复了 RTX 3070 笔记本 GPU 上由此触发的 `0x9F` 蓝屏。此改动移植自 ASSE03 的 Fork。
- “高级”页面加入功率增益（OMEN Gaming Hub 中的“智能性能增益”），并新增 2021 款 OMEN 16 的 `88F4` 和 `8912` 主板条目。
- 主窗口恢复为标准窗口，由 Windows 绘制边框、阴影和圆角，整体绘制开销也有所降低。
- Linux 上 `8D40` 的风扇曲线可达到全速，`8901` 等使用 DKMS 版 `hp-wmi` 的主板支持键盘灯效和风扇曲线。

完整发布说明见 [docs/CHANGELOG_v5.0.4.md](docs/CHANGELOG_v5.0.4.md)。

### 5.0.3

- OMEN 15-en1xxx（`88D2`）的热保护改用传感器实测的 CPU 温度，避免采用卡住的 WMI 读数。
- OMEN MAX 16z-ak000（`8DD5`）的 AMD 机型现可使用逐键灯效编辑器。
- 新增主板条目 OMEN 16-k0xxx `8A4D`（Kenyi001 贡献）、Victus 15-fb0xxx AMD `8A3C`（beamchik 提交）、Victus 16-e0xxx AMD `88EB`。
- 预装软件清理中的“移除所选项”支持同时将多个应用加入队列，后选的应用不再替换先前的选择。

[更新日志](docs/CHANGELOG_v5.0.3.md)。

### 5.0.2

- 完成引导式风扇验证后，风扇不再锁定在最后一次测试的档位。使用电池供电时，BIOS 和 NVIDIA 传感器读数不一致也不再导致 GPU 温度读数骤升。
- NVIDIA 功率解锁支持 617.14 以外的 NVIDIA 驱动版本。新增 **验证驱动程序** 按钮，后端更新为 bobshmo 的 Prophecy Power Unlocker 1.2.9。
- Victus 15 `8E5F` 支持自定义风扇曲线。AMD 曲线优化器的值舍入至最接近的步进值后，不再显示为“降级”。
- “尚未经实机确认”的警告改为可关闭的提示。OMEN 键的操作名称更易读，并新增简体中文（pkq66882 贡献）。
- 在 Linux 上，使用提供 `fan1_max` 的较新版 `hp-wmi` 驱动时，最高转速模式可达到全速。

[更新日志](docs/CHANGELOG_v5.0.2.md)。

### 5.0.1


- 从 4.x 升级时，不再卡在屏幕仍显示旧版本的状态。
- 短暂的温度尖峰或温度传感器识别错误不再使风扇持续高速运转（OMEN 16 `8E35`、Victus 15 `8E5F`）。
- Victus `8C2F`（BIOS F.08）可读取各个风扇的实际转速，由 mecaniko-tallerOS 贡献。OMEN 16-wf1xxx 的逐键灯效键盘支持设置灯光颜色，并新增 Victus 15 `8E5F` 条目。
- Linux 版改为显示实际风扇转速。使用较新版 `hp-wmi` 驱动时，最高转速模式不再导致风扇停转。`nvidia-powerd` 未运行时，`diagnose` 会发出警告。

[更新日志](docs/CHANGELOG_v5.0.1.md)。

### 5.0.0

发布于 2026-11-13。

- **性能模式可保存整机设置。** 除了功耗限制，还可保存风扇预设或自定义曲线、GPU Power Boost 档位、刷新率、灯效配置和充电上限。使用该模式的游戏配置会应用这些设置。4.x 的模式可直接加载。
- **所有灰显的控件都会说明原因。** 原因可以来自型号数据库、固件、安全规则或运行时检测。诊断导出文件也会记录相同的原因。
- **启动更快，内存占用更低。** CPU 检测省去等待 WMI 的时间，冷启动缩短约 2 秒，空闲时占用约 100 MB 内存。CI 会检查这两项指标是否达标。
- **界面更新。** 窗口会跟随当前模式的配色，支持缩放和 Windows 高对比度主题。导航项带有供屏幕阅读器识别的名称，应用的主界面框架也已翻译为俄语和土耳其语。
- **更新更安全。** 更新程序会用发行版的 `SHA256SUMS` 文件校验每个下载文件，每个发行版都提供 GitHub 构建来源证明。
- **卸载和升级更安全。** 安装程序会将风扇控制权交还给 BIOS，避免风扇持续锁定在全速。
- **支持迁移设置。** 4.x 的 `config.json` 会升级，原始文件将保留为 `config.json.schema0.bak`。

**计划在 5.1 实现、尚未纳入 5.0.0 的功能**包括为二进制文件签名（Windows SmartScreen 仍会显示“未知发布者”）、无需管理员权限运行的界面，以及其余页面的翻译。

完整发布说明见 [docs/CHANGELOG_v5.0.0.md](docs/CHANGELOG_v5.0.0.md)。涉及硬件的改动会标记为*待确认*，直到有用户反馈该改动在实际主板上有效。

## 核心功能

| 类别 | 功能 |
|---|---|
| **风扇** | 自动、全速、预设模式，以及主板能够安全支持的自定义温度曲线。一键将控制权交还 BIOS，支持引导式风扇验证。 |
| **性能** | 安静、均衡、性能和自定义模式，可同时保存风扇、GPU 加速、刷新率、灯效和充电上限设置。支持按游戏自动切换配置。 |
| **GPU** | 在受支持的固件上提供 GPU Power Boost 和 MUX 切换。支持 NVIDIA 和 AMD 监控数据，可主动启用 NVIDIA 笔记本 GPU 功率解锁。 |
| **CPU 调校** | 在机型和 BIOS 支持的情况下，可调节 Intel 降压与 TCC 偏移，也可设置 AMD 功耗限制和曲线优化器。试用设置时有崩溃保护。 |
| **灯效** | 支持 OMEN 四区和逐键灯效键盘的亮度与灯效调节，以及 Corsair、Logitech、Razer 和 OpenRGB 设备。 |
| **监控** | 显示 CPU 和 GPU 的温度、负载、功耗及风扇转速，并监控电池和内存。支持鼠标点击可穿透的悬浮窗、RTSS 帧率显示及实时托盘图标。 |
| **电池** | 电池养护充电上限，以及交流电源与电池供电配置的自动切换。 |
| **清理** | 引导卸载 OMEN Gaming Hub、扫描 HP 冗余预装软件和优化内存。 |
| **诊断** | 一键导出型号标识、功能可用性原因、风扇历史记录和固件风扇表，便于快速、准确地反馈问题。 |
| **Linux** | 提供基于 `hp-wmi`、`ec_sys` 和 hwmon 的命令行工具和桌面图形界面。 |

## 支持的硬件

OmenCore 面向 HP OMEN 和 Victus 笔记本。支持情况按主板判定，对应诊断中的 `ProductId`。未经实机验证的功能采用保守的默认设置。

| 硬件 | 支持情况 |
|---|---|
| OMEN 15 / 16 / 17 笔记本 | 主要支持对象，按型号提供风扇、模式、监控、灯效及功耗相关功能。 |
| Victus 笔记本 | 支持风扇、模式、监控和背光，GPU 功耗调节与降压功能通常不可用。 |
| OMEN MAX 16 / 17、OMEN Transcend | 已支持，部分灯效和功耗控制仍待设备用户确认。 |
| OMEN 台式机 | 支持监控、模式和清理。为安全起见禁用风扇控制写入。 |
| 其他 HP 设备和非 HP 设备 | 仅提供监控，控制功能的适用范围不覆盖这些设备。 |

如果你的主板未被识别，请参阅[申请支持你的机型](#申请支持你的机型)。

## 下载与安装

从上游的[最新发行版](https://github.com/theantipopau/omencore/releases/latest)获取文件。

| 文件 | 适用场景 |
|---|---|
| `OmenCoreSetup-5.0.4.exe` | 适用于大多数 Windows 用户。安装应用，并可选装 PawnIO 驱动。 |
| `OmenCore-5.0.4-win-x64.zip` | Windows 便携版。解压后以管理员身份运行 `OmenCore.exe`。 |
| `OmenCore-5.0.4-linux-x64.zip` | Linux 命令行工具和图形界面，包含运行所需组件。 |

### Windows

1. 下载 `OmenCoreSetup-5.0.4.exe`。
2. 运行安装程序。由于安装包尚未签名，Windows 可能会提示发布者未知。请选择 **更多信息**，再点 **仍要运行**。也可以先按下文步骤校验文件。
3. 建议保留 **PawnIO** 的勾选。只需要监控和 WMI 功能时可取消勾选。
4. 从“开始”菜单启动 OmenCore。

需要 x64 版 Windows 10（内部版本 19041 或更高）或 Windows 11。安装包已包含 .NET 8 运行时。WMI BIOS 和嵌入式控制器需要管理员权限才能访问，因此应用会以管理员身份运行。

### Linux

```bash
VERSION=5.0.4
wget "https://github.com/theantipopau/omencore/releases/download/v${VERSION}/OmenCore-${VERSION}-linux-x64.zip"
unzip "OmenCore-${VERSION}-linux-x64.zip" -d OmenCore-linux-x64
cd OmenCore-linux-x64
chmod +x omencore-cli omencore-gui

sudo ./omencore-cli status
./omencore-gui
```

需要 x64 Linux，并具备 `hp-wmi`、`ec_sys`（`write_support=1`）或兼容的 hwmon 接口。可用功能随主板和内核而有较大差异。更多信息见 [docs/LINUX_INSTALL_GUIDE.md](docs/LINUX_INSTALL_GUIDE.md)。

### 校验下载文件

上游每个发行版都会发布一份 `SHA256SUMS`，并为每个下载文件附上一份 `.sha256`。校验值由发布工作流按实际上传的文件计算。每个文件还带有 GitHub 构建来源证明，用于证明该文件由上游仓库的工作流从对应标签的提交构建。可用以下命令校验安装包。

```bash
gh attestation verify OmenCoreSetup-5.0.4.exe --repo theantipopau/omencore
```

有关杀毒软件警告，请参阅 [docs/ANTIVIRUS_FAQ.md](docs/ANTIVIRUS_FAQ.md) 和 [docs/DEFENDER_FALSE_POSITIVE.md](docs/DEFENDER_FALSE_POSITIVE.md)。

## 故障排查

| 问题 | 处理方法 |
|---|---|
| 控件呈灰显状态 | 打开“高级”页面，或导出诊断信息并查看 `capability-reasons.txt`。其中会说明具体原因，以及是否与型号、固件或安全规则有关。 |
| 风扇控制不生效 | 打开“诊断 → 引导式风扇验证”，然后导出诊断信息。 |
| 风扇持续高速运转 | 选择任意风扇模式或 **恢复 OEM 自动控制**，将控制权交还给 BIOS。 |
| PawnIO 不可用 | 重新运行安装程序并勾选 PawnIO，重启后以管理员身份运行 OmenCore。 |
| 灯效无法应用或被重置 | 关闭其他 HP 灯效工具并导出诊断信息，以记录键盘所用的后端。 |
| 电池养护失效 | 接上交流电源后重试，并在导出诊断信息时附上 BIOS 版本。 |
| 游戏内看不到悬浮窗 | 使用无边框或窗口化全屏模式。Windows 无法在独占全屏上绘制悬浮窗。 |
| Linux 提示权限不足 | 用 `sudo` 运行命令行工具。 |

Windows 日志存放在 `%LOCALAPPDATA%\OmenCore\`。在 Linux 上，运行 `./qa/collect-linux-triage.sh` 或 `sudo ./omencore-cli diagnose --report` 可收集诊断包。

## 反馈问题

打开 **诊断 → 导出**，将 ZIP 压缩包附在 [GitHub Issue](https://github.com/theantipopau/omencore/issues) 中，或发到 [Discord](https://discord.gg/9WhJdabGk8)。请说明你执行了哪些操作、预期结果和实际结果。导出包包含型号标识、功能可用性原因、风扇历史记录及日志，通常足以定位问题。

### 申请支持你的机型

如果诊断页面显示 `Unknown <Family> Model` 或“Family fallback / Low confidence”（回退到系列通用设置 / 低置信度），说明笔记本正在使用通用默认设置。可按以下步骤申请添加对应的机型条目。

1. 从诊断页面完整复制 **型号标识摘要**。
2. 记录哪些功能可用、哪些不可用，包括风扇、模式、电池养护和灯效。
3. 提交 GitHub Issue，附上上述两项信息和导出的诊断包。

新条目会从保守设置起步，等设备用户逐项在实机上确认后，再扩大支持范围。

## 从源码构建

构建此 Fork 时，将下方首行的上游克隆命令替换为 `git clone https://github.com/Prototype-v42alpha/omencore.git`，然后执行其余命令。

上游仓库的构建命令如下。

```powershell
git clone https://github.com/theantipopau/omencore.git
cd omencore
dotnet build OmenCore.sln -c Release
dotnet test OmenCore.sln
```

运行 `pwsh ./build-installer.ps1 -SingleFile` 可生成 Windows 安装包和便携版 ZIP，需要 Inno Setup。运行 `pwsh ./build-linux-package.ps1` 可生成 Linux ZIP。两个脚本都将产物写入 `artifacts/`，并附上每个文件对应的 `.sha256`。版本号仅取自 `VERSION.txt`。

测试套件包含 2,100 多项测试，覆盖机型识别、风扇曲线和安全控制的计算逻辑、诊断导出、视图模型状态，以及根据实际报告编写的回归测试。特定主板的固件是否会按代码预期响应，仍需实机验证。因此，涉及硬件的改动会保持为*待确认*，直到有设备用户回报结果。

## 参与贡献

欢迎提交实机诊断导出、确认待验证的修复是否在你的笔记本上生效、提供 Linux sysfs 快照，也欢迎贡献翻译和有针对性的缺陷修复。参与代码开发、研究和测试的贡献者列于 [CONTRIBUTORS.md](CONTRIBUTORS.md)，第三方代码的署名见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。

## 版本发布历史

| 版本 | 日期 | 说明 |
|---|---|---|
| **5.0.4** | 2026-12-01 | [更新日志](docs/CHANGELOG_v5.0.4.md)。修复性能模式将键盘灯光改为红色的问题，加入风扇转速下限和停转保护，修复屏幕关闭时的 `0x9F` 蓝屏，新增功率增益及 88F4、8912 条目，修复 Linux 上的 8D40 和 DKMS 相关问题。 |
| 5.0.3 | 2026-11-26 | [更新日志](docs/CHANGELOG_v5.0.3.md)。修复 88D2 在 CPU 温度读数卡住时的热保护，支持 8DD5 逐键灯效键盘，新增 8A4D、8A3C 和 88EB 条目。 |
| 5.0.2 | 2026-11-23 | [更新日志](docs/CHANGELOG_v5.0.2.md)。验证后交还风扇控制权，修复电池供电时的 GPU 温度读数，支持较新驱动上的 NVIDIA 功率解锁，新增简体中文。 |
| 5.0.1 | 2026-11-15 | [更新日志](docs/CHANGELOG_v5.0.1.md)。修复从 4.x 升级时卡住及虚假温度尖峰导致风扇持续高速运转的问题，修复 Linux 风扇读数和全速模式，支持 8C2F 转速读数。 |
| 5.0.0 | 2026-11-13 | [更新日志](docs/CHANGELOG_v5.0.0.md)。性能模式可保存整机设置，显示功能可用性原因，设定启动耗时和内存占用上限，更新界面，并使用校验和验证更新文件。 |
| 4.5.1 | 2026-11-10 | [更新日志](docs/CHANGELOG_v4.5.1.md)。修复 8E10 背光回归问题，涉及 V0 风扇模式字节与 8BCD 键盘布局，并新增主板条目。 |
| 4.5.0 | 2026-10-24 | [更新日志](docs/CHANGELOG_v4.5.0.md) |
| 4.4.5 | 2026-10-11 | [更新日志](docs/CHANGELOG_v4.4.5.md) |
| 4.4.1 | 2026-10-03 | [更新日志](docs/CHANGELOG_v4.4.1.md) |
| 4.4.0 | 2026-09-24 | [更新日志](docs/CHANGELOG_v4.4.0.md) |

较早的发布说明、路线图和调查记录见 [docs/](docs/)。

## 安全与免责声明

OmenCore 按原样提供。风扇控制、写入嵌入式控制器、降压、调整 GPU 功耗和 MUX 切换都可能影响系统稳定性和硬件行为。请阅读应用中的警告，并在掌握恢复方法后再启用实验性选项。

OmenCore 是独立项目，由独立团队开发，未获 HP 认可。

## 相关链接

- 官网：https://omencore.info
- 发行版：https://github.com/theantipopau/omencore/releases/latest
- 问题反馈：https://github.com/theantipopau/omencore/issues
- Discord 社群：https://discord.gg/9WhJdabGk8
- 捐赠：https://www.paypal.com/donate/?business=XH8CKYF8T7EBU

## 开源协议

本项目采用 MIT 协议，详见 [LICENSE](LICENSE)。第三方组件列于 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)，包括 LibreHardwareMonitor、Hardcodet.NotifyIcon.Wpf、PawnIO 及随包分发的厂商 RGB SDK 文件。
