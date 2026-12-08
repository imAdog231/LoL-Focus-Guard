<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**让《英雄联盟》乖乖待在后台。**
<br />
挡掉抢焦点、保留原本窗口层级，顺便自动接受匹配。

<br />

[功能介绍](#features) · [**立即下载**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [运作原理](#how-it-works) · [版本选择](#editions) · [安全性](#security) · [授权条款](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-zh-cn.svg" alt="下载最新安装包 (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">绿色便携 Admin 版</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">绿色便携 Standard 版</a>
</sub>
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

**轻量化小工具、简洁零负担、源码公开。** 排队时想刷手机、挂手游或回消息，不用再被突然弹出的 LOL 打断操作。

`轻量化小工具` · `低资源占用` · `免复杂配置` · `后台常驻`

<a id="features"></a>
## 功能介绍

<table>
<tr>
<td width="50%" valign="top">

### 🛡️ 原图层 Z-Order 防抢焦点
排队或选人弹窗时，直接把 LOL 放回它原本所在的窗口层级（例如 手游 → 记事本 → LOL，放回后仍在记事本后面）—— **完全不最小化**。

</td>
<td width="50%" valign="top">

### 🎯 人为意图与赛后自动放行
手动点击任务栏、窗口或 `Alt+Tab` 切换都会正常放行，并有防锁死保护；对局结束进入结算界面时自动暂停拦截，时长可自定义。

</td>
</tr>
<tr>
<td width="50%" valign="top">

### ⚡ 内置 LCU 实用辅助
支持匹配 **自动接受**（可调延迟）、**大乱斗 ARAM 自动抢板凳英雄**（带可视化选择器），以及指定英雄自动切换 **D / F 召唤师技能**，纯本地 `127.0.0.1` HTTPS 运行。

</td>
<td width="50%" valign="top">

### 🚀 随 LOL 自动启动
支持 **随 LOL 客户端自动启动（Auto-launch with LoL Client）**，开机后台轻量监听，检测到 `LeagueClientUx.exe` 启动时自动唤起，关闭 LOL 后保持托盘常驻。

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 🎨 8 套主题配色与 8 国语言
支持实时切换 **深邃黑（Dark）**、**石墨灰（Gray）**、**纯净白（Light）**、**毛玻璃（Glass）**、**暗影岛（Shadow）**、**海克斯（Hextech）**、**德玛西亚（Demacia）**、**艾欧尼亚（Ionia）** 8 套主题，以及 **8 国语言界面**，配置自动保存在 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

</td>
<td width="50%" valign="top">

### 💬 快捷喊话（实验性可选）
独立放置在 **实验性功能** 分页（默认关闭），支持自定义热键发送队伍／全体消息，并新增 **开关连发模式**（可调间隔 `≥300ms`）与醒目的运行状态提示。

</td>
</tr>
</table>

<a id="how-it-works"></a>
## 运作原理

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard 架构示意图" width="880" />
</div>

<br />

程序通过 Windows 事件挂钩监听前台切换，当 `LeagueClientUx.exe` 在后台自己跳出来抢焦点时，将焦点还给原本正在操作的窗口，并把 LOL 直接放回原本的上一层窗口后方而不最小化。

<details>
<summary>技术细节：图层锚点追踪、意图判断与 LCU API</summary>

- **图层锚点（Z-Order）**：定期记录排在 LOL 上方的有效普通窗口，拦截时通过 `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` 精准归位。
- **人为意图判断**：同步检测鼠标点击（`GetAsyncKeyState` + `WindowFromPoint`）与 `Alt+Tab` / 任务栏切换，区分玩家手动操作与后台弹窗。
- **本地 LCU HTTPS API**：仅连接至 `127.0.0.1` 处理匹配自动接受、赛后阶段检测与选人辅助。

</details>

<a id="editions"></a>
## 版本选择

| 版本 | UAC 权限 | 普通窗口 | 提权窗口（管理员手游／模拟器） | 适用对象 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推荐)* | `requireAdministrator` | 支持 | **完整兼容** | **兼容高权限（UAC）游戏与模拟器** |
| **Standard 版** | `asInvoker`（免 UAC） | 支持 | 无法抢回（`Error 5`） | **不支持部分高权限（UAC）游戏／模拟器** |

> [!TIP]
> **双击安装与自动唤起：** 运行 `LoL-Focus-Guard-Setup.exe` 可单选 **Admin** 或 **Standard** 版，并自由勾选「创建桌面快捷方式」与「创建 Windows 开始菜单快捷方式」。进入软件后可开启 **「随 LOL 客户端自动启动」**。

> [!NOTE]
> **Windows SmartScreen 提示：** 本项目为无付费商业数字签名的免费源码公开软件，首次运行若出现警告窗口，请点击 **「更多信息 → 仍要运行」** 即可。

<a id="security"></a>
## 安全性、验证与杀软说明

- **透明构建与校验：** 所有发行版均由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 从公开源码编译，并附上 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 内的 **VirusTotal** 扫描链接，以及 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 来源证明。
- **核心功能（Riot Vanguard 兼容）：** 防抢焦点与 LCU 辅助为 100% 纯外部 API 操作——零 DLL 注入、零游戏内存读写、不修改任何游戏文件，且无任何游戏内输入模拟。
- **实验性功能（默认关闭）：** 快捷喊话（`RegisterHotKey` + 硬件扫描码 `SendInput`）独立放置于「实验性功能」分页且默认关闭，仅在 `League of Legends.exe` 处于前台时生效。

<details>
<summary>为何 VirusTotal 可能出现个别引擎（如 Bkav Pro 1/68）启发式误报与验证方式</summary>

- 本工具因未购买商业代码签名证书，且使用 **.NET 8 单文件封装** 与标准 **Win32 窗口 API**（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），VirusTotal 上偶有个别冷门杀毒引擎（如 **Bkav Pro**，`1/68`）出现启发式误报，一线主流杀软均正常通过。
- 你可以在 PowerShell 运行 `Get-FileHash <文件> -Algorithm SHA256` 核对完整 SHA-256 哈希值、查看 **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 的 VirusTotal 报告，或运行 `.\build.ps1` 自行编译验证。

</details>

<a id="license"></a>
## 授权与商业合作

- 本项目采用 **[PolyForm Noncommercial 1.0.0](../../LICENSE)** 授权发布，仅供个人免费使用与学习交流。
- **禁止未授权盈利：** 未经作者明确书面许可，严禁任何形式的商业使用、转售、打包收费、内嵌于盈利产品或任何盈利行为。
- **商业合作与授权：** 若有商业授权、合作或定制集成需求，欢迎通过 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 联系。

<a id="build"></a>
## 本地编译方式

<details>
<summary>展开开发者构建命令（.NET 8 SDK）</summary>

```powershell
# 需安装 Windows x64 + .NET 8.0 SDK
.\build.ps1
```

构建输出位于 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
