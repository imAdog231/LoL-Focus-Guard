<div align="center">

<img src="assets/logo.svg" alt="LoL Focus Guard Logo" width="96" />

<h1>LoL Focus Guard</h1>

<p><strong>防止《英雄聯盟》客戶端背景搶焦點，同時完整保留原本的視窗堆疊圖層。</strong></p>

<p>
  <a href="README.md">English</a> ·
  <strong>繁體中文</strong> ·
  <a href="README.zh-CN.md">简体中文</a>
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
  <img src="assets/btn-download-zh-tw.svg" alt="下載最新安裝檔 (.exe)" width="310" />
</a>

<p>
  <sub>
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">免安裝 Standard 版</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">免安裝 Admin 版</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases">查看所有版本</a>
  </sub>
</p>

</div>

---

## ✨ 功能特色

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🛡️ 保留原圖層防搶焦點</h3>
      <p>監聽 <code>LeagueClientUx.exe</code> 搶焦點行為，<strong>不最小化 LOL</strong>，直接將焦點還給原視窗並把 LOL 塞回原本圖層後方。內建 25ms 人類意圖偵測與 1500ms 連續點擊防鎖死保底。</p>
    </td>
    <td width="50%" valign="top">
      <h3>⚡ LCU 配對自動接受</h3>
      <p>透過本機 LCU HTTPS API 偵測對戰確認，支援自訂 <code>0.0 ～ 5.0 秒</code> 延遲自動接受配對，不再錯過進房。</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🏁 賽後結算自動放行</h3>
      <p>支援 LCU <code>EndOfGame</code> 與 <code>League of Legends.exe</code> 結束雙重偵測，自動開啟可調式 <code>5 ～ 120 秒</code> 結算畫面放行倒數。</p>
    </td>
    <td width="50%" valign="top">
      <h3>🎲 ARAM 搶角與自動換技能</h3>
      <p><em>選配功能（預設關閉）：</em>支援單中板凳優先清單自動換角、英雄對應 D/F 召喚師技能自動套用，搭配三頁籤深色 WPF 介面與系統工作列常駐。</p>
    </td>
  </tr>
</table>

---

## 📦 版本選擇與下載

| 版本 | UAC 權限 | 一般視窗（瀏覽器、Discord） | 提權視窗（管理員手遊／模擬器） | 適用對象 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(預設推薦)* | `requireAdministrator` | ✅ 完整防護 | ✅ **完整相容** | 同時遊玩管理員權限遊戲／模擬器 |
| **Standard Mode** | `asInvoker`（無 UAC） | ✅ 完整防護 | ❌ 無法搶回（`Error 5`） | 一般文書與非提權應用程式 |

> [!TIP]
> **推薦使用雙擊安裝檔：** 下載執行 `LoL-Focus-Guard-Setup.exe`，即可在安裝精靈單選 **Admin** 或 **Standard** 版，並勾選「建立桌面捷徑」與「開機自動啟動（縮小至系統工作列）」。所有設定會自動儲存於 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為無商業數位簽章的開源軟體，初次執行若出現警告視窗，請點擊 **「其他資訊 → 仍要執行」** 即可正常啟動。

---

## ⚙️ 運作原理與架構

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard 架構示意圖" width="880" />
</div>

<br />

---

## 🔒 安全性、驗證與防毒說明

- **透明建置與 SHA-256 校驗：** 所有發行版本（`LoL-Focus-Guard-Setup.exe`、`LoL-Focus-Guard-Standard.exe`、`LoL-Focus-Guard-Admin.exe`）皆由 **GitHub Actions** 直接從公開原始碼自動建置，每個 Release 均附上：
  - `SHA256SUMS.txt` 校驗檔，可在 PowerShell 執行 `Get-FileHash <檔案> -Algorithm SHA256` 核對。
  - Release Notes 內直接提供每個執行檔的 **VirusTotal** 掃描連結。
  - **GitHub Build Provenance** 建置來源證明，確保執行檔確實源自本儲存庫的公開原始碼。
- **防毒誤報與 SmartScreen 說明：** 本專案為免費開源軟體，未購買付費商業數位簽章；且為了精準判斷人為點擊與還原視窗圖層，使用了標準 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分防毒軟體的啟發式掃描可能出現少數誤報或觸發 Windows SmartScreen 提示。如有任何疑慮，歡迎直接檢視完整原始碼，或執行 `.\build.ps1` 於本機自行編譯。
- **Riot Vanguard 相容性：** 堅持 **100% 純外部 API 操作**——**零 DLL 注入**、**零遊戲記憶體讀寫**、**不修改任何遊戲檔案**，僅呼叫標準 Windows User32/DWM API 與 Riot 官方本機 **LCU HTTPS API**（`127.0.0.1`），與 **Riot Vanguard** 完全相容。

---

## 🛠️ 開發者自行編譯

<details>
<summary>點擊展開本機建置指令（.NET 8 SDK）</summary>

### 環境需求
- Windows x64 + [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### 建置雙版本單檔執行檔

```powershell
.\build.ps1
```

若使用自訂路徑的 `dotnet.exe`：

```powershell
.\build.ps1 -DotnetPath "C:\path\to\dotnet.exe"
```

建置輸出位於 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>

---

## 📄 授權條款

採用 [MIT License](LICENSE) 開源授權。
