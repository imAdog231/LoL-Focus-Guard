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
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**下載雙擊安裝檔 (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [免安裝 Admin 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [免安裝 Standard 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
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

`輕量低佔用` · `介面簡潔` · `雙擊即用` · `背景常駐不打擾`

<a id="features"></a>
## 功能介紹

- **擋掉 LOL 搶焦點，但不把視窗最小化**：排隊或選角跳出來時，直接把 LOL 壓回它原本所在的視窗層數（例如 手遊 → 記事本 → LOL，壓完還是在記事本後面），正在打字或玩別的遊戲完全不會被打斷。
- **分辨你是手動點還是系統亂跳**：自己點工作列、點視窗或 `Alt+Tab` 切過去都會正常放行，並有防鎖死機制，不會把自己鎖在外面。
- **賽後結算自動放行**：打完一場要看數據時不會亂擋，放行秒數可以在介面裡自己調。
- **內建 LCU 實用小功能**：支援配對自動接受（可調延遲）、單中 ARAM 自動搶板凳英雄，以及指定英雄自動切換 D/F 召喚師技能（進階功能預設關閉，有需要再開）。
- **三語即時切換與工作列常駐**：支援英文、繁體中文、簡體中文即時切換免重啟，關閉視窗可縮小至系統工作列，設定會自動保存在 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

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
| **Admin 版** *(推薦)* | `requireAdministrator` | 支援 | **完整相容** | 同時遊玩 UAC 管理員遊戲／模擬器 |
| **Standard 版** | `asInvoker`（免 UAC） | 支援 | 無法搶回（`Error 5`） | 一般文書與非提權應用程式 |

> [!TIP]
> **雙擊安裝檔：** 執行 `LoL-Focus-Guard-Setup.exe` 可在精靈頁面單選 **Admin** 或 **Standard** 版，並自由勾選「建立桌面捷徑」與「開機自動啟動（縮小至系統工作列）」。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為無付費商業數位簽章的免費原始碼公開軟體，初次執行若出現警告視窗，請點擊 **「其他資訊 → 仍要執行」** 即可。

<a id="security"></a>
## 安全性、驗證與防毒說明

- **透明建置與校驗：** 所有發行版皆由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 從公開原始碼建置，並附上 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 內的 **VirusTotal** 掃描連結，以及 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 來源證明。
- **核心功能（Riot Vanguard 相容）：** 防搶焦點與 LCU 輔助為 100% 純外部 API 操作——零 DLL 注入、零遊戲記憶體讀寫、不修改任何遊戲檔案，且無任何遊戲內輸入模擬。
- **快捷發話（實驗性選配，預設關閉）：** 預設為關閉狀態；僅於手動啟用時透過 Windows `RegisterHotKey` 註冊熱鍵，並僅在前景為 `League of Legends.exe` 時以標準硬體掃描碼 `SendInput` 模擬聊天輸入，請自行斟酌使用。

<details>
<summary>為何防毒軟體可能出現啟發式誤報與本機驗證方式</summary>

- 本專案為免費原始碼公開軟體（Source-Available），未購買商業數位簽章。
- 為了精準判斷點擊與還原視窗圖層，使用了標準 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分防毒軟體的啟發式掃描偶爾可能誤報。
- 你可以在 PowerShell 執行 `Get-FileHash <檔案> -Algorithm SHA256` 核對雜湊值、查看 **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 的 VirusTotal 報告，或執行 `.\build.ps1` 自行編譯。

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
