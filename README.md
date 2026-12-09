<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="assets/logo-wordmark-light.svg" />
  <img src="assets/logo-wordmark-dark.svg" alt="LoL AFK2Ready" width="360" />
</picture>

<h1>LoL AFK2Ready</h1>

**人在掛機也能秒就緒的英雄聯盟純外部對局輔助工具**
<br />
**防 LOL 強制彈窗與背景搶焦點** · **配對自動接受** · **自動 Ban／Pick** · **自選換技能** · **自動換角色**

<br />

[核心功能](#features) · [**立即下載**](https://github.com/imAdog231/LoL-AFK2Ready/releases/latest) · [運作原理](#how-it-works) · [版本比較](#editions) · [安全性與合規](#security) · [授權條款](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-AFK2Ready?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-AFK2Ready/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-AFK2Ready/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="assets/btn-download-zh-tw.svg" alt="下載最新安裝程式 (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-AFK2Ready/releases/latest/download/LoL-Focus-Guard-Admin.exe">可攜版 Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-AFK2Ready/releases/latest/download/LoL-Focus-Guard-Standard.exe">可攜版 Standard</a>
</sub>
<br />
<sub>Admin 模式支援高權限（UAC）遊戲與模擬器 · Standard 模式免 UAC 提權</sub>

<br /><br />

<sub>
  <strong>繁體中文</strong> ·
  <a href="docs/i18n/README.zh-CN.md">简体中文</a> ·
  <a href="docs/i18n/README.ja.md">日本語</a> ·
  <a href="docs/i18n/README.ko.md">한국어</a> ·
  <a href="docs/i18n/README.es.md">Español</a> ·
  <a href="docs/i18n/README.de.md">Deutsch</a> ·
  <a href="docs/i18n/README.fr.md">Français</a>
</sub>

</div>

---

## 你也受夠 LoL 一直跳視窗嗎？

列隊的時候想滑個手機、看部影片，或是在玩別款遊戲？  
結果刷手遊刷到一半，配對成功視窗直接把你拉回桌面；  
影片看到最精彩的地方，畫面突然被強制切走；  
甚至打其他遊戲打到團戰關鍵時刻，LoL 的選角通知直接跳到最上面把你蓋掉——

**真的，很躁。**

**LoL AFK2Ready** 的目標很簡單：**讓 LoL 安靜待在背景，不要搶你畫面。**  
透過純外部視窗圖層還原引擎，無論跳出配對確認、進入選角或階段切換，客戶端都會被自動退回原本的視窗後方，讓你專心把正在做的事做完；同時幫你把配對、Ban／Pick、技能與換角一次處理到位。

## 它可以幫你做什麼？

1. **配對自動接受**  
   偵測到對戰配對跳出立即自動點擊接受（支援 `0.0`～`5.0` 秒延遲），倒水、上廁所、回訊息都不怕漏接或進入列隊懲罰。
2. **自動 Ban / Pick**  
   在召喚峽谷依照你的優先順位自動預選禁角與喜好英雄，支援「倒數結束前自動確認 Ban」與「倒數剩餘秒數自動鎖定（Lock-In）」，自動避開隊友預選與已選英雄。
3. **自選換技能**  
   同時支援**單中區（ARAM）**與**召喚峽谷區（Summoner's Rift）**，依英雄或模式預設自動切換 D / F 召喚師技能（單中區自動過濾重擊／傳送），進房後無須手動匆忙調整。
4. **自動換角色**  
   單中模式（ARAM）支援設定願望英雄清單與順位，一有隊友換掉或板凳釋出心儀英雄立即秒搶交換，再也不怕手速慢搶不到想玩的角色。

<p align="left">
  <img src="https://img.shields.io/badge/純外部工具-1E293B?style=flat-square" alt="純外部工具" />
  <img src="https://img.shields.io/badge/零記憶體讀寫-1E293B?style=flat-square" alt="零記憶體讀寫" />
  <img src="https://img.shields.io/badge/Vanguard%20相容-1E293B?style=flat-square" alt="Vanguard 相容" />
  <img src="https://img.shields.io/badge/系統匣常駐-1E293B?style=flat-square" alt="系統匣常駐" />
</p>

<p align="center">
  <img src="docs/assets/preview.png" alt="LoL AFK2Ready 介面預覽" width="820" />
</p>

<a id="features"></a>
## 核心功能一覽（v2.6.5）

### 1. 防止 LOL 強制彈窗與視窗保護
- **非侵入式 Z-Order 防搶焦點**：當配對跳出或選角階段切換導致 `LeagueClientUx.exe` 強制搶佔前景時，自動將 LOL 退回原本視窗圖層後方（例如 `其他遊戲 -> 記事本 -> LoL` 仍保持在記事本後方），不最小化視窗、不中斷目前操作；主頁面、大廳與列隊階段放行不誤觸 `BLOCK`。
- **各模式與階段彈窗細項設定（召喚峽谷／單中）**：支援獨立自訂配對確認、預選、Ban 角、選角鎖定與其他背景強制彈窗的攔截／放行規則，並新增預設不攔截的「**進遊戲讀取畫面（Loading Screen）**」與「**阻擋結算畫面（Post-Game）**」可選攔截開關。
- **智慧放行與結算保護**：手動點擊 LOL 視窗或使用 `Alt+Tab` 切換時立即放行；對戰結束自動暫停保護並放行結算畫面（預設 `7` 秒，支援 `5`～`120` 秒自訂）。
- **一鍵重啟客戶端介面（Restart UX）**：程式頂部提供快捷按鈕，遇到 LOL 客戶端大廳卡頓或黑屏時一鍵重啟前端介面，無須整套重登。

### 2. 自動接受配對（Auto Ready-Check）
- 偵測到對戰配對跳出即透過本地 LCU API 自動點擊接受，支援 **`0.0`～`5.0` 秒**自訂接受延遲，掛機倒水、回訊息也不怕漏接或進入懲罰。

### 3. ARAM 單中與召喚峽谷分區自動選角
- **單中區（ARAM）**：
  - **願望清單秒搶與板凳交換**：依順位搶下心儀英雄，支援選角板凳即時交換搶角。
  - **ARAM 專屬 D / F 召喚師技能**：支援單中英雄個別規則與預設雙技能配置，並自動過濾單中無效技能（如重擊、傳送）。
- **召喚峽谷區（Summoner's Rift）**：
  - **自動 Ban 角**：依順位自動預選禁角，並可開啟「倒數結束前自動確認 Ban」（自動避開隊友預選角與重複設定）。
  - **自動亮角與倒數鎖定**：輪到自己選角時自動亮出喜好英雄，並可設定剩餘秒數門檻自動鎖定（Lock-In）。
  - **召喚峽谷專屬 D / F 召喚師技能**：依英雄獨立配置閃現、點燃、傳送、重擊等召喚師技能組合。

### 4. 選角大廳與結算自動化
- **一鍵多人戰績速查（OP.GG / U.GG）**：進入選角大廳後可一鍵或透過快捷鍵開啟同隊隊友的 OP.GG / U.GG 戰績總覽。
- **選角大廳自動發話** *(Beta 搶先體驗)*：進房自動發送預設喊路或溝通訊息，支援自訂延遲毫秒與單場防重複送出。
- **結算自動按讚（Auto Honor）** *(Beta 搶先體驗)*：對戰結束自動依策略按讚隊友（支援指定玩家／隨機隊友／優先預組隊友）。
- **結算自動再來一局與自動列隊**：結算完成後自動點擊「再來一局」，回到房間大廳後自動開始尋找下一場對戰。

### 5. 實用輔助與個人化體驗
- **獨立「繁簡切換」工具（僅支援 Windows 預設輸入法）**：位於左側「功能導覽」獨立分頁，支援遊戲聊天框開啟中按 `F8` 即時切換微軟注音「繁體／簡體中文」輸出模式（同一行混打免清空免重開），並整合**發送前繁簡雙向自動轉換**（關閉／繁轉簡／簡轉繁）；**注意：輸入法即時切換僅支援 Windows 預設輸入法，不支援第三方輸入法**。
- **熱鍵發話／一鍵摳字** *(預設關閉，全通道開放)*：支援「常用按鍵下拉快選」與「互動式組合鍵／特殊鍵位錄製」（支援 `Ctrl`／`Alt`／`Shift`／`Win`、`F1`～`F24`、數字小鍵盤與特殊鍵）及既有規則直接編輯按鍵，提供單次發送、開關連發（Beta 預設 `F10`、僅包圍 `League of Legends.exe` 視窗之單一不搶焦點紅框提示）與隨機語錄池 *(Beta)*。
- **9 套英雄聯盟城邦主題與 8 國語言**：即時切換無須重啟，包含 `黑（Dark）`、`灰（Gray）`、`白（Light）`、`玻璃（Glass）`、`暗影島（Shadow）`、`海克斯（Hextech）`、`諾克薩斯（Noxus）`、`極地（Freljord）`、`愛歐尼亞（Ionia）`，支援繁體中文、簡體中文、English、日本語、한국어、Español、Deutsch、Français。
- **多設定檔管理與樹狀細粒度匯出／匯入**：支援頂部多設定檔切換與兩層樹狀細粒度勾選匯出／合併覆蓋匯入；支援 **一般版（Stable）** 與 **搶先體驗版（Beta）** 雙通道線上檢查更新（含 SHA-256 校驗與 Beta 免 UAC Zip 一鍵更新）。

<a id="how-it-works"></a>
## 技術合規與運作原理

<div align="center">
  <img src="docs/architecture.svg" alt="LoL AFK2Ready 系統架構" width="880" />
</div>

<br />

**LoL AFK2Ready** 採用 **純外部視窗 Z-Order 還原引擎 ＋ 本地 LCU HTTPS API 整合**：

- **Z-Order 視窗圖層引擎**：透過 Windows 事件勾點與原生 API（`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`）追蹤前景視窗與圖層錨點，搭配真實滑鼠／鍵盤意圖偵測（`GetAsyncKeyState` + `WindowFromPoint`），精準區分手動點擊切換與客戶端未經允許的背景彈窗。
- **本地 LCU HTTPS API（`127.0.0.1`）**：僅透過讀取 `LeagueClientUx.exe` 啟動參數或 `lockfile` 與本地英雄聯盟客戶端通訊，執行配對接受、Ban／選角、召喚師技能設定、戰績查詢與結算流程控制。
- **零侵入設計**：**零記憶體讀寫、零 DLL 注入、零修改任何遊戲檔案**，完整相容 **Riot Vanguard** 反作弊系統。

<a id="editions"></a>
## 版本比較（Admin vs Standard）

| 版本 | UAC 權限 | 一般視窗／瀏覽器 | 高權限（UAC）遊戲與模擬器 | 適用情境 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(推薦)* | `requireAdministrator` | 支援 | **完整支援** | **遊玩高權限遊戲或使用 Android 模擬器時必選** |
| **Standard Mode** | `asInvoker`（免提權） | 支援 | 無法攔截（`Win32 Error 5`） | 僅搭配一般權限視窗且不希望跳出 UAC 提示 |

> [!TIP]
> **安裝與自動啟動：** 執行 `LoL-Focus-Guard-Setup.exe` 可選擇安裝 **Admin** 或 **Standard** 版本，並於系統設定啟用「**隨 Windows 開機自動啟動**」或「**隨英雄聯盟客戶端自動啟動**（`--watch-lol`）」。所有設定皆儲存於本機 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為免費開源軟體，未購買商業程式碼簽章憑證，首次執行時 Windows 可能顯示 SmartScreen 警告，點擊「**詳細資訊 → 仍要執行**」即可。

<a id="security"></a>
## 安全性、驗證與防毒說明

- **公開透明的 CI 建置與雜湊驗證**：所有發行版本皆由 **[GitHub Actions](https://github.com/imAdog231/LoL-AFK2Ready/actions)** 直接從公開原始碼自動編譯，隨附 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-AFK2Ready/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-AFK2Ready/releases/latest)** 內的 VirusTotal 掃描連結，以及 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-AFK2Ready/attestations)** 來源證明。
- **核心與實驗性功能邊界**：防搶焦點與 LCU 輔助皆為 100% 純外部操作；遊戲內快捷發話預設關閉並嚴格限制僅於 `League of Legends.exe` 位於前景時觸發。
- **關於偶發防毒誤報**：因可攜版採用 **.NET 8 單一執行檔封裝**且呼叫標準 **Win32 視窗控制 API**（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），少數冷門防毒引擎偶爾可能觸發啟發式誤報；使用者可自行以 `Get-FileHash <檔案> -Algorithm SHA256` 核對雜湊或從原始碼自行編譯。

<a id="license"></a>
## 授權條款與商業使用

- 本專案採用 **[PolyForm Noncommercial License 1.0.0](LICENSE)** 授權條款，僅供個人免費與教育研究使用。
- **嚴禁任何商業用途**：未經作者明確書面許可，禁止任何形式的販售、轉售、付費搭售、整合至商業軟體或營利行為。
- 如有商業授權或客製化合作需求，請透過 [GitHub Issues](https://github.com/imAdog231/LoL-AFK2Ready/issues) 聯繫。

<a id="build"></a>
## 從原始碼建置

<details>
<summary>本機建置指令（需 Windows x64 + .NET 8.0 SDK）</summary>

```powershell
.\build.ps1
```

建置產物將輸出至 `dist/` 目錄：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
