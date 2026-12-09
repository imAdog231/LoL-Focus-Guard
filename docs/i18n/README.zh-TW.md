<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL AFK2Ready" width="360" />
</picture>

<h1>LoL AFK2Ready</h1>

**人在掛機也能秒就緒的英雄聯盟純外部對局輔助工具**
<br />
**防 LOL 強制彈窗** · **配對自動接受** · **自動 Ban／Pick** · **自選換技能** · **自動換角色**

<br />

[它可以幫你做什麼](#features) · [**立即下載**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [運作原理](#how-it-works) · [版本比較](#editions) · [安全性與合規](#security) · [授權條款](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-zh-tw.svg" alt="下載最新安裝程式 (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">可攜版 Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">可攜版 Standard</a>
</sub>
<br />
<sub>Admin 模式支援高權限（UAC）遊戲與模擬器 · Standard 模式免 UAC 提權</sub>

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

## 你也受夠 LoL 一直跳視窗嗎？

排隊的時候想滑個手機、看部影片，或是在玩別款遊戲？  
結果刷手遊刷到一半，配對成功視窗直接把你拉回桌面；  
影片看到最精彩的地方，畫面突然被強制切走；  
甚至打其他遊戲打到團戰關鍵時刻，LoL 的選角通知直接跳到最上面把你蓋掉——

**真的，很躁。**

**LoL AFK2Ready** 的目標很簡單：**讓 LoL 安靜待在背景，不要搶你畫面。**

<p align="left">
  <img src="https://img.shields.io/badge/純外部工具-1E293B?style=flat-square" alt="純外部工具" />
  <img src="https://img.shields.io/badge/零記憶體讀寫-1E293B?style=flat-square" alt="零記憶體讀寫" />
  <img src="https://img.shields.io/badge/Vanguard%20相容-1E293B?style=flat-square" alt="Vanguard 相容" />
  <img src="https://img.shields.io/badge/系統匣常駐-1E293B?style=flat-square" alt="系統匣常駐" />
</p>

<p align="center">
  <img src="../assets/preview.png" alt="LoL AFK2Ready 介面預覽" width="820" />
</p>

<a id="features"></a>
## 它可以幫你做什麼？（v2.6.6）

- **防止 LOL 強制彈窗（Z-Order 防搶焦點）**：把背景跳出的 `LeagueClientUx.exe` 退回原本視窗後方、不最小化；支援召喚峽谷／單中各階段細項（含預設不攔截的「讀取畫面」與「結算畫面」開關），主頁面、大廳與列隊階段放行不誤觸。
- **配對自動接受**：偵測配對跳出立即自動點擊接受（可調 `0.0`～`5.0` 秒延遲），不怕漏接懲罰。
- **自動 Ban / Pick**：召喚峽谷依順位自動禁角、亮角與倒數鎖定，自動避開隊友預選角。
- **自選換技能（D / F）**：單中區與召喚峽谷分開管理，依英雄或模式自動切換 D / F 技能（單中自動過濾重擊／傳送）。
- **自動換角色（ARAM 搶板凳）**：單中願望清單順位秒搶與板凳即時交換，不再手速慢搶不到愛角。
- **實用輔助與個人化**：一鍵多人戰績速查（OP.GG / U.GG）、一鍵重啟客戶端介面、自動再來一局／列隊、遊戲內 `F8` 繁簡切換與雙向轉換、熱鍵發話（Beta 預設 `F10`）、多設定檔與樹狀細粒度匯出／匯入、**9 套城邦主題**與 **8 國語言**。

<a id="how-it-works"></a>
## 技術合規與運作原理

<div align="center">
  <img src="../architecture.svg" alt="LoL AFK2Ready 系統架構" width="880" />
</div>

<br />

- **Z-Order 視窗圖層引擎**：透過 `SetWinEventHook` + `SetWindowPos` + `GetAsyncKeyState` / `WindowFromPoint` 精準區分玩家手動點擊與背景彈窗。
- **本地 LCU HTTPS API（`127.0.0.1`）**：僅與本地英雄聯盟客戶端通訊，執行配對接受、Ban／選角、召喚師技能與戰績查詢。
- **零侵入設計**：零記憶體讀寫、零 DLL 注入、零修改遊戲檔案，完整相容 **Riot Vanguard**。

<a id="editions"></a>
## 版本比較（Admin vs Standard）

| 版本 | UAC 權限 | 一般視窗／瀏覽器 | 高權限（UAC）遊戲與模擬器 | 適用情境 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(推薦)* | `requireAdministrator` | 支援 | **完整支援** | **遊玩高權限遊戲或使用 Android 模擬器時必選** |
| **Standard Mode** | `asInvoker`（免提權） | 支援 | 無法攔截（`Win32 Error 5`） | 僅搭配一般權限視窗且不希望跳出 UAC 提示 |

> [!TIP]
> **安裝與自動啟動：** 執行 `LoL-Focus-Guard-Setup.exe` 可選擇安裝 **Admin** 或 **Standard** 版本，並於系統設定啟用開機自啟或隨 LOL 自動啟動（`--watch-lol`）。設定皆儲存於 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為免費開源軟體，未購買商業程式碼簽章憑證，首次執行若出現警告請點擊「**詳細資訊 → 仍要執行**」。

<a id="security"></a>
## 安全性、驗證與防毒說明

- **公開透明的 CI 建置**：所有發行版皆由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 從公開原始碼建置，隨附 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 內的 VirusTotal 掃描連結與 **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**。
- **偶發防毒誤報**：.NET 8 單一執行檔與標準 Win32 視窗 API 偶爾可能被少數冷門防毒引擎誤報；可透過 `Get-FileHash <檔案> -Algorithm SHA256` 核對雜湊或自行編譯。

<a id="license"></a>
## 授權條款與商業使用

- 採用 **[PolyForm Noncommercial License 1.0.0](../../LICENSE)** 授權條款，僅供個人免費與教育研究使用。
- **嚴禁商業用途**：未經明確書面許可禁止販售、轉售、付費搭售或商業整合；合作需求請洽 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues)。

<a id="build"></a>
## 從原始碼建置

<details>
<summary>本機建置指令（需 Windows x64 + .NET 8.0 SDK）</summary>

```powershell
.\build.ps1
```

建置產物輸出至 `dist/`：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
