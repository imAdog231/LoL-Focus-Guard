<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**讓《英雄聯盟》乖乖待在背景。**
<br />
擋掉搶焦點、保留原本視窗層數，順便自動接受配對。

<br />

[功能介紹](#features) · [**立即下載**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [運作原理](#how-it-works) · [版本選擇](#editions) · [安全性](#security) · [授權條款](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-zh-tw.svg" alt="下載最新安裝檔 (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">免安裝 Admin 版</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">免安裝 Standard 版</a>
</sub>
<br />
<sub>Admin 版相容 UAC 遊戲／模擬器 · Standard 版免 UAC</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <strong>繁體中文</strong> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <a href="./README.ja.md">日本語</a> ·
  <a href="./README.ko.md">한국어</a> ·
  <a href="./README.es.md">Español</a> ·
  <a href="./README.de.md">Deutsch</a> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**輕量、簡潔、原始碼公開。** 排隊時想滑手機、掛手遊或回訊息，不用再被突然跳出來的 LOL 打斷操作。

<p align="left">
  <img src="https://img.shields.io/badge/Lightweight%20Utility-1E293B?style=flat-square" alt="Lightweight Utility" />
  <img src="https://img.shields.io/badge/Low%20Memory-1E293B?style=flat-square" alt="Low Memory" />
  <img src="https://img.shields.io/badge/Zero--Config-1E293B?style=flat-square" alt="Zero-Config" />
  <img src="https://img.shields.io/badge/Tray%20Resident-1E293B?style=flat-square" alt="Tray Resident" />
</p>

<p align="center">
  <img src="../assets/preview.png" alt="LoL Focus Guard UI" width="820" />
</p>

<a id="features"></a>
## 功能介紹

- **原圖層 Z-Order 防搶焦點**：排隊跳出或選角切換時，直接將 LOL 壓回原本所在的視窗層級後方（例如 手遊 → 記事本 → LOL，壓完還是在記事本後面），不最小化視窗、不中斷打字或遊玩其他遊戲；具備手動點擊與 `Alt+Tab` 自動放行與防鎖死保護，對戰結束結算畫面自動暫停攔截（預設 `8` 秒，可自訂）。
- **LCU 自動接受與選角輔助**：純本機 `127.0.0.1` HTTPS 通訊，支援配對自動接受（可調延遲）、單中（ARAM）願望清單自動搶板凳（內建英雄頭像與定位分類選擇器），以及全模式／指定模式英雄自動切換召喚師技能（D / F）。
- **8 套介面主題與 8 國語言**：內建 4 套極簡主題（黑、灰、白、玻璃）與 4 套英雄聯盟宇宙主題（暗影島、海克斯、德瑪西亞、愛歐尼亞），支援英、繁中、簡中、日、韓、西、德、法 8 國介面語言即時切換。
- **自動化啟動、版本更新與隱私遮罩診斷**：支援隨 Windows 開機自啟、隨 LOL 客戶端自動喚起（`--watch-lol`）、關閉縮小至系統工作列常駐；內建啟動檢查更新、SHA-256 校驗自動安裝、更新日誌（What's New），以及自動遮罩個資的問題回報與診斷報告工具。
- **一鍵摳字（實驗性選配）**：獨立收納於「實驗性功能」分類（預設關閉），透過 Windows 註冊熱鍵與硬體掃描碼僅在 `League of Legends.exe` 位於前景時發送預設訊息，支援單次發送與開關連發模式（可調間隔 `≥300ms` 與狀態提示）。

<details>
<summary>主題配色、啟動模式與設定保存細節</summary>

- **9 套內建主題**：`黑（Dark）`、`灰（Gray）`、`白（Light）`、`玻璃（Glass）`、`暗影島（Shadow）`、`海克斯（Hextech）`、`諾克薩斯（Noxus）`、`極地（Freljord）`、`愛歐尼亞（Ionia）`。
- **雙啟動模式**：可在「系統設定」自由開啟 **隨 Windows 開機自動啟動**（`--minimized`）或 **隨 LOL 客戶端自動啟動**（`--watch-lol` 背景監聽）。
- **設定保存**：所有偏好自動保存於 `%LocalAppData%\LoL-Focus-Guard\settings.json`。
- **三層漸進通道**：支援 `dev` → `beta` → `stable` 三層通道架構與 `--channel <stable|beta|dev>` 啟動參數覆蓋，測試通道各自隔離於 `settings.beta.json` / `settings.dev.json`。

</details>

<a id="how-it-works"></a>
## 運作原理

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard 架構示意圖" width="880" />
</div>

<br />

程式透過 Windows 事件掛鉤監聽前景切換，當 `LeagueClientUx.exe` 在背景自己跳出來搶焦點時，將焦點還給原本正在操作的視窗，並把 LOL 直接壓回原本的上一層視窗後方而不最小化。

<details>
<summary>技術細節：圖層錨點追蹤、意圖判斷與 LCU API</summary>

- **圖層錨點（Z-Order）**：定期記錄排在 LOL 上方的有效一般視窗，攔截時透過 `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` 精準歸位。
- **人為意圖判斷**：同步偵測滑鼠點擊（`GetAsyncKeyState` + `WindowFromPoint`）與 `Alt+Tab` / 工作列切換，區分玩家手動操作與背景彈窗。
- **本機 LCU HTTPS API**：僅連線至 `127.0.0.1` 處理配對自動接受、賽後階段偵測與選角輔助。

</details>

<a id="editions"></a>
## 版本選擇

| 版本 | UAC 權限 | 一般視窗 | 提權視窗（管理員手遊／模擬器） | 適用對象 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推薦)* | `requireAdministrator` | 支援 | **完整相容** | **相容高權限（UAC）遊戲與模擬器** |
| **Standard 版** | `asInvoker`（免 UAC） | 支援 | 無法搶回（`Error 5`） | **不支援部分高權限（UAC）遊戲／模擬器** |

> [!TIP]
> **雙擊安裝與啟動選項：** 執行 `LoL-Focus-Guard-Setup.exe` 可單選 **Admin** 或 **Standard** 版，並自由勾選建立桌面捷徑、開始選單捷徑或開機自動啟動；也可在軟體「系統設定」頁切換隨 Windows 啟動或隨 LOL 客戶端自動喚起。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為無付費商業數位簽章的免費原始碼公開軟體，初次執行若出現警告視窗，請點擊 **「其他資訊 → 仍要執行」** 即可。

<a id="security"></a>
## 安全性、驗證與防毒說明

- **透明建置與校驗：** 所有發行版皆由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 從公開原始碼建置，並附上 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 內的 **VirusTotal** 掃描連結，以及 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 來源證明。
- **核心功能（Riot Vanguard 相容）：** 防搶焦點與 LCU 輔助為 100% 純外部 API 操作——零 DLL 注入、零遊戲記憶體讀寫、不修改任何遊戲檔案，且無任何遊戲內輸入模擬。
- **實驗性功能（預設關閉）：** 一鍵摳字（`RegisterHotKey` + 硬體掃描碼 `SendInput`）獨立放置於「實驗性功能」分類且預設關閉，僅於 `League of Legends.exe` 位於前景時觸發，請自行斟酌使用。

<details>
<summary>為何 VirusTotal 可能出現個別引擎（如 Bkav Pro 1/68）啟發式誤報與驗證方式</summary>

- 本工具因未購買商業程式碼簽章憑證，且使用 **.NET 8 單檔封裝** 與標準 **Win32 視窗 API**（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），VirusTotal 上偶有個別冷門防毒引擎（如 **Bkav Pro**，`1/68`）出現啟發式誤報，一線主流防毒皆正常通過。
- 你可以在 PowerShell 執行 `Get-FileHash <檔案> -Algorithm SHA256` 核對完整 SHA-256 雜湊值、查看 **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 的 VirusTotal 報告，或執行 `.\build.ps1` 自行編譯驗證。

</details>

<a id="license"></a>
## 授權與商業合作

- 本專案採用 **[PolyForm Noncommercial 1.0.0](../../LICENSE)** 授權釋出，僅供個人免費使用與學習交流。
- **禁止未授權營利：** 未經作者明確書面許可，嚴禁任何形式的商業使用、轉售、打包收費、內嵌於營利產品或任何營利行為。
- **商業合作與授權：** 若有商業授權、合作或客製化整合需求，歡迎透過 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 聯繫。

<a id="build"></a>
## 本機編譯方式

<details>
<summary>展開開發者建置指令（.NET 8 SDK）</summary>

```powershell
# 需安裝 Windows x64 + .NET 8.0 SDK
.\build.ps1
```

建置輸出位於 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
