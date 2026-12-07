# LoL Focus Guard

[English](README.md) | **繁體中文** | [简体中文](README.zh-CN.md)

一款輕量、非侵入式的 Windows 桌面工具（C# / .NET 8 WPF），專門防止 **《英雄聯盟》客戶端（`LeagueClientUx.exe`）** 在背景自動搶奪鍵盤焦點或覆蓋目前視窗，同時**完整保留視窗原本的堆疊圖層（Z-Order）**，並內建 **LCU 配對自動接受** 與 **賽後結算畫面自動放行**。

![架構示意圖](docs/architecture.svg)

---

## 專案動機

在排隊等待配對或切換到其他遊戲、記事本、瀏覽器時，LOL 客戶端經常會在背景突然強制跳到最上層搶走焦點（例如跳出對戰確認、進入選角階段等）。

傳統做法通常只能直接把 LOL 最小化，但會導致無法確認畫面或操作不便。**LoL Focus Guard** 採用原圖層還原引擎：

- 當你的視窗順序是 **第 1 層：其他遊戲 → 第 2 層：記事本 → 第 3 層：LOL 客戶端** 時，若 LOL 自動搶焦點，工具會將焦點保留在 **第 1 層**，並把 LOL 精準塞回 **第 3 層（記事本後方）**，完全不最小化。

---

## 功能特色

- **視窗防搶焦點與原圖層還原引擎（Focus Guard）**：
  - 使用 `SetWinEventHook` 監聽 `EVENT_SYSTEM_FOREGROUND`，並每 `150ms` 巡檢記錄排在 LOL 上方的有效一般視窗作為圖層錨點。
  - 攔截時不最小化 LOL，而是透過 `AttachThreadInput` + `BringWindowToTop` + `SetForegroundWindow` 將焦點還給原本最上層視窗，再以 `SetWindowPos` 將 LOL 塞回原圖層後方（失敗時退回 `HWND_BOTTOM`）。
- **精準排除人類操作 ＋ 防鎖死機制**：
  - 即時同步呼叫 `GetAsyncKeyState` 與 `WindowFromPoint`，搭配 `25ms` 背景輸入追蹤（`800ms` 放行窗口），確保點擊 LOL、工作列或 `Alt+Tab` / `Win` 切換順暢不卡頓。
  - **連續點擊防鎖死保底**：剛攔截完的 `1500ms` 內，若游標位於 LOL 視窗內且近 `600ms` 有滑鼠點擊，視為人類操作直接強制放行。
- **賽後結算畫面自動放行（雙重偵測）**：
  - **LCU API 偵測**：當 `gameflow-phase` 進入 `WaitingForStats`、`PreEndOfGame` 或 `EndOfGame` 時自動放行。
  - **行程備案（Fallback）**：監控遊戲本體 `League of Legends.exe`，偵測到遊戲結束關閉時自動給予 `15 秒` 結算放行窗口。
- **配對自動接受（Auto-Accept via Local LCU API）**：
  - 自動讀取本機 `LeagueClientUx.exe` 啟動參數或 `lockfile` 建立本機 HTTPS 連線。
  - 提供開關與 `0.0` ～ `5.0` 秒延遲設定，偵測到 `/lol-matchmaking/v1/ready-check` 為 `InProgress` 時自動接受對戰。
- **深色現代 WPF 介面與系統工作列常駐**：
  - 頂部即時顯示執行權限（`Standard Mode` / `Admin Mode`）、LOL 偵測狀態與 LCU API 階段。
  - 內建顏色區分的即時事件記錄（保留最新 200 筆）與一鍵清除功能。
  - 支援關閉視窗縮小至 System Tray，右鍵選單可快速切換開關或結束程式。

---

## Standard vs Admin 雙版本比較

| 比較項目 | `LoL-Focus-Guard-Standard.exe` | `LoL-Focus-Guard-Admin.exe` |
| :--- | :--- | :--- |
| **UAC Manifest 權限** | `asInvoker`（無需管理員權限） | `requireAdministrator`（啟動請求管理員） |
| **一般視窗（瀏覽器、記事本、Discord）** | 完整防搶與原圖層還原 | 完整防搶與原圖層還原 |
| **提權視窗（以管理員執行的手遊／模擬器）** | 無法搶回焦點（Win32 錯誤碼 5） | **完整相容**，可正常還原焦點與圖層 |
| **適用情境** | 一般文書與非提權應用程式 | 搭配系統管理員權限執行的遊戲或模擬器 |

---

## 運作原理與 Riot Vanguard 安全性說明

本工具堅持 **100% 純外部 API 操作**：

- **零 DLL 注入**
- **零遊戲記憶體讀寫**
- **不修改任何遊戲檔案**

僅使用標準 Windows User32 / DWM API（`SetWinEventHook`、`SetWindowPos`、`GetAsyncKeyState`）以及 Riot 官方本機客戶端 LCU HTTPS API（`127.0.0.1`），與 **Riot Vanguard** 反作弊系統完全相容。

---

## 下載與安裝

### 方式一：Windows 雙擊安裝檔（推薦）
1. 前往 [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases) 下載 **`LoL-Focus-Guard-Setup.exe`**。
2. 雙擊執行安裝精靈，可依需求單選安裝 **Admin Mode（管理員版，預設推薦）** 或 **Standard Mode（免管理員版）**，並勾選「建立桌面捷徑」與「開機自動啟動（縮小至系統工作列）」。
3. 開啟後依需求切換「防搶焦點」、「配對自動接受（可調延遲秒數）」與「賽後結算自動放行」。

### 方式二：免安裝綠色單檔版（Portable）
於 [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases) 下載 **`LoL-Focus-Guard-Admin.exe`** 或 **`LoL-Focus-Guard-Standard.exe`**，無需安裝即可直接執行。

> **Windows SmartScreen 提示說明：** 本專案為無商業數位簽章的開源軟體，第一次執行若出現 Windows 已保護您的電腦提示，請點擊 **「其他資訊 → 仍要執行」** 即可（屬開源專案無簽章之正常現象）。

4. 關閉主視窗可縮小至系統工作列常駐，右鍵點擊圖示即可快速切換開關或退出。

---

## 開發建置指令

### 環境需求

- Windows x64 + [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 建置雙版本執行檔

```powershell
.\build.ps1
```

若使用自訂路徑的 `dotnet.exe`：

```powershell
.\build.ps1 -DotnetPath "C:\path\to\dotnet.exe"
```

建置完成後會輸出至 `dist/` 目錄：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

---

## 授權條款

[MIT License](LICENSE)
