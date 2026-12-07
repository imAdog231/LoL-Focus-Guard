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
  <img src="https://img.shields.io/github/license/imAdog231/LoL-Focus-Guard?style=flat-square&color=3FB950" alt="MIT License" />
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
</p>

</div>

---

## ✨ 功能特色

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🛡️ 保留原图层防抢焦点</h3>
      <p>监听 <code>LeagueClientUx.exe</code> 抢焦点行为，<strong>不最小化 LOL</strong>，直接将焦点还给原窗口并把 LOL 放回原本图层后方。内置 25ms 人类意图检测与 1500ms 连续点击防锁死保底。</p>
    </td>
    <td width="50%" valign="top">
      <h3>⚡ LCU 匹配自动接受</h3>
      <p>通过本地 LCU HTTPS API 检测对局确认，支持自定义 <code>0.0 ～ 5.0 秒</code> 延迟自动接受匹配，不再错过进房。</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🏁 赛后结算自动放行</h3>
      <p>支持 LCU <code>EndOfGame</code> 与 <code>League of Legends.exe</code> 退出双重检测，自动开启可调式 <code>5 ～ 120 秒</code> 结算界面放行倒计时。</p>
    </td>
    <td width="50%" valign="top">
      <h3>🎲 大乱斗抢英雄与自动换技能</h3>
      <p><em>可选功能（默认关闭）：</em>支持大乱斗板凳优先清单自动换角、英雄对应 D/F 召唤师技能自动应用，搭配三标签页深色 WPF 界面与系统托盘常驻。</p>
    </td>
  </tr>
</table>

---

## 📦 版本选择与下载

| 版本 | UAC 权限 | 普通窗口（浏览器、Discord） | 提权窗口（管理员手游／模拟器） | 适用场景 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(默认推荐)* | `requireAdministrator` | ✅ 完整防护 | ✅ **完整兼容** | 同时游玩管理员权限游戏／模拟器 |
| **Standard Mode** | `asInvoker`（无 UAC） | ✅ 完整防护 | ❌ 无法抢回（`Error 5`） | 一般办公与非提权应用程序 |

> [!TIP]
> **推荐使用双击安装包：** 下载运行 `LoL-Focus-Guard-Setup.exe`，即可在安装向导单选 **Admin** 或 **Standard** 版，并勾选“创建桌面快捷方式”与“开机自动启动（最小化到系统托盘）”。所有配置会自动保存至 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

> [!NOTE]
> **Windows SmartScreen 提示：** 本项目为无商业数字签名的开源软件，首次运行若出现警告提示，请点击 **“更多信息 → 仍要运行”** 即可正常启动。

---

## ⚙️ 运行原理与架构

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard 架构示意图" width="880" />
</div>

<br />

---

## 🔒 安全性、验证与杀毒说明

- **透明构建与 SHA-256 校验：** 所有发行版本（`LoL-Focus-Guard-Setup.exe`、`LoL-Focus-Guard-Standard.exe`、`LoL-Focus-Guard-Admin.exe`）均由 **GitHub Actions** 直接从公开源码自动构建，每个 Release 均附带：
  - `SHA256SUMS.txt` 校验文件，可在 PowerShell 执行 `Get-FileHash <文件> -Algorithm SHA256` 核对。
  - Release Notes 内直接提供每个可执行文件的 **VirusTotal** 扫描链接。
  - **GitHub Build Provenance** 构建来源证明，确保可执行文件确实源自本仓库的公开源码。
- **杀毒误报与 SmartScreen 说明：** 本项目为免费开源软件，未购买付费商业数字签名；且为了精准判断人为点击与还原窗口图层，使用了标准 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分杀毒软件的启发式扫描可能出现少数误报或触发 Windows SmartScreen 提示。如有任何疑虑，欢迎直接审阅完整源码，或执行 `.\build.ps1` 在本地自行编译。
- **Riot Vanguard 兼容性：** 坚持 **100% 纯外部 API 操作**——**零 DLL 注入**、**零游戏内存读写**、**不修改任何游戏文件**，仅调用标准 Windows User32/DWM API 与 Riot 官方本地 **LCU HTTPS API**（`127.0.0.1`），与 **Riot Vanguard** 完全兼容。

---

## 🛠️ 开发者自行编译

<details>
<summary>点击展开本地构建指令（.NET 8 SDK）</summary>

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

---

## 📄 开源协议

采用 [MIT License](LICENSE) 开源协议。
