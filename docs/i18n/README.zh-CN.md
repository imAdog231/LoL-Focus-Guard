<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**让《英雄联盟》乖乖待在后台。**
<br />
挡掉抢焦点、保留原本窗口层数，顺便自动接受匹配。

<br />

[功能介绍](#features) · [**立即下载**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [运行原理](#how-it-works) · [版本选择](#editions) · [安全性](#security) · [授权条款](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**下载双击安装包 (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [免安装 Admin 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [免安装 Standard 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin 版兼容 UAC 游戏／模拟器 · Standard 版免 UAC</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <strong>简体中文</strong> ·
  <a href="./README.ja.md">日本語</a> ·
  <a href="./README.ko.md">한국어</a> ·
  <a href="./README.es.md">Español</a> ·
  <a href="./README.de.md">Deutsch</a> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**轻量、简洁、源码公开。** 排队时想刷手机、挂手游或回消息，不用再被突然弹出来的 LOL 打断操作。

`轻量低占用` · `界面简洁` · `双击即用` · `后台常驻不打扰`

<a id="features"></a>
## 功能介绍

- **挡掉 LOL 抢焦点，但不把窗口最小化**：匹配或选人弹出时，直接把 LOL 放回它原本所在的窗口层数（例如 手游 → 记事本 → LOL，压完还是在记事本后面），正在打字或玩别的游戏完全不会被打断。
- **分辨你是手动点还是系统乱跳**：自己点任务栏、点窗口或 `Alt+Tab` 切过去都会正常放行，并有防锁死机制，不会把自己锁在外面。
- **赛后结算自动放行**：打完一场要看数据时不会乱挡，放行秒数可以在界面里自己调。
- **内置 LCU 实用小功能**：支持匹配自动接受（可调延迟）、大乱斗 ARAM 自动抢板凳英雄，以及指定英雄自动切换 D/F 召唤师技能（进阶功能默认关闭，有需要再开）。
- **三语实时切换与托盘常驻**：支持英文、繁体中文、简体中文实时切换免重启，关闭窗口可缩小至系统托盘，配置会自动保存在 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

<a id="how-it-works"></a>
## 运行原理

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard 架构示意图" width="880" />
</div>

<br />

程序通过 Windows 事件钩子监听前台切换，当 `LeagueClientUx.exe` 在后台自己跳出来抢焦点时，将焦点还给原本正在操作的窗口，并把 LOL 直接放回原本的上一层窗口后方而不最小化。

<details>
<summary>技术细节：图层锚点追踪、意图判断与 LCU API</summary>

- **图层锚点（Z-Order）**：定期记录排在 LOL 上方的有效普通窗口，拦截时通过 `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` 精准归位。
- **人为意图判断**：同步检测鼠标点击（`GetAsyncKeyState` + `WindowFromPoint`）与 `Alt+Tab` / 任务栏切换，区分玩家手动操作与后台弹窗。
- **本地 LCU HTTPS API**：仅连接至 `127.0.0.1` 处理匹配自动接受、赛后阶段检测与选人辅助。

</details>

<a id="editions"></a>
## 版本选择

| 版本 | UAC 权限 | 普通窗口 | 提权窗口（管理员手游／模拟器） | 适用场景 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推荐)* | `requireAdministrator` | 支持 | **完整兼容** | 同时游玩 UAC 管理员游戏／模拟器 |
| **Standard 版** | `asInvoker`（免 UAC） | 支持 | 无法抢回（`Error 5`） | 一般办公与非提权应用程序 |

> [!TIP]
> **双击安装包：** 运行 `LoL-Focus-Guard-Setup.exe` 可在向导页面单选 **Admin** 或 **Standard** 版，并自由勾选“创建桌面快捷方式”与“开机自动启动（最小化到系统托盘）”。

> [!NOTE]
> **Windows SmartScreen 提示：** 本项目为无付费商业数字签名的免费源码公开软件，首次运行若出现警告提示，请点击 **“更多信息 → 仍要运行”** 即可。

<a id="security"></a>
## 安全性、验证与杀毒说明

- **透明构建与校验：** 所有发行版均由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 从公开源码构建，并附带 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 内的 **VirusTotal** 扫描链接，以及 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 来源证明。
- **核心功能（Riot Vanguard 兼容）：** 防抢焦点与 LCU 辅助为 100% 纯外部 API 操作——零 DLL 注入、零游戏内存读写、不修改任何游戏文件，且无任何游戏内输入模拟。
- **快捷喊话（实验性可选，默认关闭）：** 默认为关闭状态；仅在手动启用时通过 Windows `RegisterHotKey` 注册热键，并仅在前台为 `League of Legends.exe` 时以标准硬件扫描码 `SendInput` 模拟聊天输入，请自行斟酌使用。

<details>
<summary>为何杀毒软件可能出现启发式误报与本地验证方式</summary>

- 本项目为免费源码公开软件（Source-Available），未购买商业数字签名。
- 为了精准判断点击与还原窗口图层，使用了标准 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分杀毒软件的启发式扫描偶尔可能误报。
- 你可以在 PowerShell 执行 `Get-FileHash <文件> -Algorithm SHA256` 核对哈希值、查看 **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 的 VirusTotal 报告，或执行 `.\build.ps1` 自行编译。

</details>

<a id="license"></a>
## 授权与商业合作

- 本项目采用 **[PolyForm Noncommercial 1.0.0](../../LICENSE)** 授权协议发布，仅供个人免费使用与学习交流。
- **禁止未授权营利：** 未经作者明确书面许可，严禁任何形式的商业使用、转售、打包收费、内嵌于营利产品或任何营利行为。
- **商业合作与授权：** 若有商业授权、合作或定制化集成需求，欢迎通过 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 联系。

<a id="build"></a>
## 本地编译方式

<details>
<summary>展开开发者构建指令（.NET 8 SDK）</summary>

```powershell
# 需安装 Windows x64 + .NET 8.0 SDK
.\build.ps1
```

构建输出位于 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
