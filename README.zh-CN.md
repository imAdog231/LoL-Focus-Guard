<div align="center">

<img src="assets/logo.svg" alt="LoL Focus Guard Logo" width="96" />

<h1>LoL Focus Guard</h1>

<p><strong>防止《英雄联盟》客户端后台抢焦点，同时完整保留原本的窗口堆叠图层。</strong></p>

<p>
  <a href="README.md">English</a> ·
  <a href="README.zh-TW.md">繁體中文</a> ·
  <strong>简体中文</strong>
</p>

<p>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest">
    <img src="https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&color=0AC8B9&label=Release" alt="Latest Release" />
  </a>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases">
    <img src="https://img.shields.io/github/downloads/imAdog231/LoL-Focus-Guard/total?style=flat-square&color=C89B3C&label=Downloads" alt="Total Downloads" />
  </a>
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D6?style=flat-square&logo=windows" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square&logo=dotnet" alt=".NET 8 WPF" />
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-Non--Commercial-C89B3C?style=flat-square" alt="Non-Commercial License" />
  </a>
  <img src="https://img.shields.io/badge/Riot%20Vanguard-Compatible-2EA043?style=flat-square" alt="Vanguard Compatible" />
</p>

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest">
  <img src="assets/btn-download-zh-cn.svg" alt="下载最新安装包 (.exe)" width="310" />
</a>

<p>
  <sub>
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">免安装 Standard 版</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">免安装 Admin 版</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases">查看所有版本</a>
  </sub>
  <br />
  <sub>Admin 版（推荐，兼容管理员权限手游／模拟器）· Standard 版（免 UAC，仅适用普通窗口）</sub>
</p>

</div>

---

## 功能介绍

排队等匹配或选人时，我们常会在旁边挂手游、回消息或处理自己的事，结果《英雄联盟》客户端一弹出来就直接把画面盖掉、打断操作。这套工具就是为了让你安心做自己的事，不被后台的 LOL 乱抢焦点而设计的：

- **挡掉 LOL 抢焦点，但不把窗口最小化**：匹配或选人弹出时，直接把 LOL 放回它原本所在的窗口层数（例如 手游 → 记事本 → LOL，压完还是在记事本后面），你正在打字或玩别的游戏完全不会被打断。
- **分辨你是手动点还是系统乱跳**：自己点任务栏、点窗口或 `Alt+Tab` 切过去都会正常放行，并有防锁死机制，不会把自己锁在外面。
- **赛后结算自动放行**：打完一场要看数据时不会乱挡，放行秒数可以在界面里自己调。
- **内置 LCU 实用小功能**：支持匹配自动接受（可调延迟）、大乱斗 ARAM 自动抢板凳英雄，以及指定英雄自动切换 D/F 召唤师技能（进阶功能默认关闭，有需要再开）。
- **三语实时切换与托盘常驻**：支持英文、繁体中文、简体中文实时切换免重启，关闭窗口可缩小至系统托盘，配置会自动保存在 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

---

## 运行原理

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard 架构示意图" width="880" />
</div>

<br />

程序通过 Windows 事件钩子监听前台切换，平时会记住排在 LOL 上方的正常窗口位置。当 `LeagueClientUx.exe` 在后台自己跳出来抢焦点时，工具会把焦点还给你原本正在操作的窗口，并将 LOL 直接放回原本的上一层窗口后方而不最小化；同时通过本地 LCU HTTPS API 处理匹配自动接受、赛后结算放行与选人小功能。

---

## 版本选择

| 版本 | UAC 权限 | 普通窗口（浏览器、Discord） | 提权窗口（管理员手游／模拟器） | 适用场景 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推荐)* | `requireAdministrator` | 支持 | **完整兼容** | 同时游玩管理员权限游戏／模拟器 |
| **Standard 版** | `asInvoker`（免 UAC） | 支持 | 无法抢回（`Error 5`） | 一般办公与非提权应用程序 |

> [!TIP]
> **推荐使用双击安装包：** 运行 `LoL-Focus-Guard-Setup.exe` 可在向导页面直接单选 **Admin** 或 **Standard** 版，并自由勾选“创建桌面快捷方式”与“开机自动启动（最小化到系统托盘）”。

> [!NOTE]
> **Windows SmartScreen 提示：** 本项目为无付费商业数字签名的免费源码公开软件（Source-Available），首次运行若出现警告提示，请点击 **“更多信息 → 仍要运行”** 即可正常启动。

---

## 安全性、验证与杀毒说明

- **透明构建与 SHA-256 校验：** 所有发行版本（`LoL-Focus-Guard-Setup.exe`、`LoL-Focus-Guard-Standard.exe`、`LoL-Focus-Guard-Admin.exe`）均由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 直接从公开源码自动构建，每个 Release 均附带：
  - [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt) 校验文件，可在 PowerShell 执行 `Get-FileHash <文件> -Algorithm SHA256` 核对。
  - **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 内直接提供每个可执行文件的 **VirusTotal** 扫描链接。
  - **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 构建来源证明，确保可执行文件确实源自本仓库的公开源码。
- **杀毒误报与 SmartScreen 说明：** 本项目为免费源码公开软件（Source-Available），未购买付费商业数字签名；且为了精准判断人为点击与还原窗口图层，使用了标准 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分杀毒软件的启发式扫描可能出现少数误报或触发 Windows SmartScreen 提示。如有任何疑虑，欢迎直接审阅完整源码，或执行 `.\build.ps1` 在本地自行编译。
- **Riot Vanguard 兼容性：** 坚持 100% 纯外部 API 操作——零 DLL 注入、零游戏内存读写、不修改任何游戏文件，仅调用标准 Windows User32/DWM API 与 Riot 官方本地 LCU HTTPS API（`127.0.0.1`），与 Riot Vanguard 完全兼容。

> **[前往 GitHub Releases 查看最新版本 VirusTotal 杀毒扫描链接与 SHA-256 校验表 →](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**

---

## 授权与商业合作

- 本项目采用 **[PolyForm Noncommercial 1.0.0](LICENSE)** 授权协议发布，仅供个人免费使用与学习交流。
- **禁止未授权营利：** 未经作者明确书面许可，严禁任何形式的商业使用、转售、打包收费、内嵌于营利产品或用于任何营利行为。
- **商业合作与授权：** 若有厂商、团队或开发者对商业合作、授权或定制化集成感兴趣，欢迎通过 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 与我联系。

---

## 本地编译方式

<details>
<summary>点击展开开发者构建指令（.NET 8 SDK）</summary>

### 环境需求
- Windows x64 + [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 构建双版本单文件可执行文件

```powershell
.\build.ps1
```

若使用自定义路径的 `dotnet.exe`：

```powershell
.\build.ps1 -DotnetPath "C:\path\to\dotnet.exe"
```

构建输出位于 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
