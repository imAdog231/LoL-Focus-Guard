# LoL Focus Guard

[English](README.md) | [繁體中文](README.zh-TW.md) | **简体中文**

一款轻量、非侵入式的 Windows 桌面工具（C# / .NET 8 WPF），专门防止 **《英雄联盟》客户端（`LeagueClientUx.exe`）** 在后台自动抢夺键盘焦点或覆盖当前窗口，同时**完整保留窗口原本的堆叠图层（Z-Order）**，并内置 **LCU 匹配自动接受** 与 **赛后结算界面自动放行**。

![架构示意图](docs/architecture.svg)

---

## 项目动机

在排队等待匹配或切换到其他游戏、记事本、浏览器时，LOL 客户端经常会在后台突然强制跳到最上层抢走焦点（例如弹出对局确认、进入选人阶段等）。

传统做法通常只能直接把 LOL 最小化，但会导致无法确认界面或操作不便。**LoL Focus Guard** 采用原图层还原引擎：

- 当你的窗口顺序是 **第 1 层：其他游戏 → 第 2 层：记事本 → 第 3 层：LOL 客户端** 时，若 LOL 自动抢焦点，工具会将焦点保留在 **第 1 层**，并把 LOL 精准放回 **第 3 层（记事本后方）**，完全不最小化。

---

## 功能特色

- **窗口防抢焦点与原图层还原引擎（Focus Guard）**：
  - 使用 `SetWinEventHook` 监听 `EVENT_SYSTEM_FOREGROUND`，并每 `150ms` 巡检记录排在 LOL 上方的有效普通窗口作为图层锚点。
  - 拦截时不最小化 LOL，而是通过 `AttachThreadInput` + `BringWindowToTop` + `SetForegroundWindow` 将焦点还给原本最上层窗口，再以 `SetWindowPos` 将 LOL 放回原图层后方（失败时退回 `HWND_BOTTOM`）。
- **精准排除人类操作 ＋ 防锁死机制**：
  - 实时同步调用 `GetAsyncKeyState` 与 `WindowFromPoint`，搭配 `25ms` 后台输入追踪（`800ms` 放行窗口），确保点击 LOL、任务栏或 `Alt+Tab` / `Win` 切换顺畅不卡顿。
  - **连续点击防锁死保底**：刚拦截完的 `1500ms` 内，若光标位于 LOL 窗口内且近 `600ms` 有鼠标点击，视为人类操作直接强制放行。
- **赛后结算界面自动放行（双重检测 ＋ 自定义放行秒数）**：
  - **LCU API 检测**：当 `gameflow-phase` 进入 `WaitingForStats`、`PreEndOfGame` 或 `EndOfGame` 时触发放行。
  - **进程备选（Fallback）**：监控游戏本体 `League of Legends.exe` 结束时同步触发放行。
  - **可调放行持续时间（`5`～`120` 秒，默认 `15` 秒）**：可按电脑性能自定义结算放行秒数，界面实时显示倒计时状态。
- **匹配自动接受（Auto-Accept via Local LCU API）**：
  - 自动读取本地 `LeagueClientUx.exe` 启动参数或 `lockfile` 建立本地 HTTPS 连接。
  - 提供开关与 `0.0` ～ `5.0` 秒延迟设置，检测到 `/lol-matchmaking/v1/ready-check` 为 `InProgress` 时自动接受对局。
- **大乱斗抢英雄与召唤师技能对应（默认关闭，模块化选配）**：
  - 通过 LCU `/lol-game-data/assets/v1/champion-summary.json` 与 `summoner-spells.json` 动态加载并缓存最新英雄与召唤师技能列表。
  - **ARAM 自动抢板凳英雄**：创建并上下排序“优先抢角愿望清单”，板凳出现优先级高于当前英雄时自动换角（含防呆冷却）。
  - **英雄对应自动切换召唤师技能**：设置“指定英雄 → D 键 ＋ F 键技能”（可选全部模式／仅限大乱斗 ARAM／仅限召唤师峡谷），选人或换角后自动应用。
- **侧边栏三标签页深色 WPF 界面与配置持久化**：
  - 清晰划分为 **防抢焦点与匹配（Focus & Queue）**、**大乱斗与技能（ARAM & Spells）**、**实时事件日志（Live Log）** 三大标签页。
  - 所有开关、愿望清单与技能规则自动保存至 `%LocalAppData%\LoL-Focus-Guard\settings.json`。
  - 支持颜色区分实时日志（保留最新 200 条）与关闭缩小至系统托盘常驻。

---

## Standard vs Admin 双版本对比

| 对比项目 | `LoL-Focus-Guard-Standard.exe` | `LoL-Focus-Guard-Admin.exe` |
| :--- | :--- | :--- |
| **UAC Manifest 权限** | `asInvoker`（无需管理员权限） | `requireAdministrator`（启动请求管理员） |
| **普通窗口（浏览器、记事本、Discord）** | 完整防抢与原图层还原 | 完整防抢与原图层还原 |
| **提权窗口（以管理员运行的手游／模拟器）** | 无法抢回焦点（Win32 错误码 5） | **完整兼容**，可正常还原焦点与图层 |
| **适用场景** | 一般办公与非提权应用程序 | 搭配系统管理员权限运行的游戏或模拟器 |

---

## 运行原理与 Riot Vanguard 安全性说明

本工具坚持 **100% 纯外部 API 操作**：

- **零 DLL 注入**
- **零游戏内存读写**
- **不修改任何游戏文件**

仅使用标准 Windows User32 / DWM API（`SetWinEventHook`、`SetWindowPos`、`GetAsyncKeyState`）以及 Riot 官方本地客户端 LCU HTTPS API（`127.0.0.1`），与 **Riot Vanguard** 反作弊系统完全兼容。

---

## 下载与安装

### 方式一：Windows 双击安装程序（推荐）
1. 前往 [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases) 下载 **`LoL-Focus-Guard-Setup.exe`**。
2. 双击运行安装向导，可按需单选安装 **Admin Mode（管理员版，默认推荐）** 或 **Standard Mode（免管理员版）**，并勾选“创建桌面快捷方式”与“开机自动启动（最小化到系统托盘）”。
3. 打开后按需切换“防抢焦点”、“匹配自动接受（可调延迟秒数）”与“赛后结算自动放行”。

### 方式二：免安装绿色单文件版（Portable）
于 [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases) 下载 **`LoL-Focus-Guard-Admin.exe`** 或 **`LoL-Focus-Guard-Standard.exe`**，无需安装即可直接运行。

> **Windows SmartScreen 提示说明：** 本项目为无商业数字签名的开源软件，第一次运行若出现 Windows 已保护你的电脑提示，请点击 **“更多信息 → 仍要运行”** 即可（属开源项目无签名的正常现象）。

4. 关闭主窗口可缩小至系统托盘常驻，右键点击图标即可快速切换开关或退出。

---

## 开发构建指令

### 环境需求

- Windows x64 + [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 构建双版本可执行文件

```powershell
.\build.ps1
```

若使用自定义路径的 `dotnet.exe`：

```powershell
.\build.ps1 -DotnetPath "C:\path\to\dotnet.exe"
```

构建完成后会输出至 `dist/` 目录：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

---

## 开源协议

[MIT License](LICENSE)
