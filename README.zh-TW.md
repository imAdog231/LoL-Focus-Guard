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
  <a href="LICENSE">
    <img src="https://img.shields.io/badge/License-Non--Commercial-C89B3C?style=flat-square" alt="Non-Commercial License" />
  </a>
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
  <br />
  <sub>Admin 版（推薦，可相容管理員權限手遊／模擬器）· Standard 版（免 UAC，僅適用一般視窗）</sub>
</p>

</div>

---

## 功能介紹

排隊等配對或選角時，我們常會在旁邊掛手遊、回訊息或處理自己的事，結果《英雄聯盟》客戶端一跳出來就直接把畫面蓋掉、打斷操作。這套工具就是為了讓你安心做自己的事，不被背景的 LOL 亂搶畫面而設計的：

- **擋掉 LOL 搶焦點，但不把視窗最小化**：排隊或選角跳出來時，直接把 LOL 壓回它原本所在的視窗層數（例如 手遊 → 記事本 → LOL，壓完還是在記事本後面），你正在打字或玩別的遊戲完全不會被打斷。
- **分辨你是手動點還是系統亂跳**：自己點工作列、點視窗或 `Alt+Tab` 切過去都會正常放行，並有防鎖死機制，不會把自己鎖在外面。
- **賽後結算自動放行**：打完一場要看數據時不會亂擋，放行秒數可以在介面裡自己調。
- **內建 LCU 實用小功能**：支援配對自動接受（可調延遲）、單中 ARAM 自動搶板凳英雄，以及指定英雄自動切換 D/F 召喚師技能（進階功能預設關閉，有需要再開）。
- **三語即時切換與工作列常駐**：支援英文、繁體中文、簡體中文即時切換免重啟，關閉視窗可縮小至系統工作列，設定會自動保存在 `%LocalAppData%\LoL-Focus-Guard\settings.json`。

---

## 運作原理

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard 架構示意圖" width="880" />
</div>

<br />

程式透過 Windows 事件掛鉤監聽前景切換，平時會記住排在 LOL 上方的正常視窗位置。當 `LeagueClientUx.exe` 在背景自己跳出來搶焦點時，工具會把焦點還給你原本正在操作的視窗，並將 LOL 直接壓回原本的上一層視窗後方而不最小化；同時透過本機 LCU HTTPS API 處理配對自動接受、賽後結算放行與選角小功能。

---

## 版本選擇

| 版本 | UAC 權限 | 一般視窗（瀏覽器、Discord） | 提權視窗（管理員手遊／模擬器） | 適用對象 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推薦)* | `requireAdministrator` | 支援 | **完整相容** | 同時遊玩管理員權限遊戲／模擬器 |
| **Standard 版** | `asInvoker`（免 UAC） | 支援 | 無法搶回（`Error 5`） | 一般文書與非提權應用程式 |

> [!TIP]
> **推薦使用雙擊安裝檔：** 執行 `LoL-Focus-Guard-Setup.exe` 可在精靈頁面直接單選 **Admin** 或 **Standard** 版，並自由勾選「建立桌面捷徑」與「開機自動啟動（縮小至系統工作列）」。

> [!NOTE]
> **Windows SmartScreen 提示：** 本專案為無付費商業數位簽章的免費原始碼公開軟體（Source-Available），初次執行若出現警告視窗，請點擊 **「其他資訊 → 仍要執行」** 即可正常啟動。

---

## 安全性、驗證與防毒說明

- **透明建置與 SHA-256 校驗：** 所有發行版本（`LoL-Focus-Guard-Setup.exe`、`LoL-Focus-Guard-Standard.exe`、`LoL-Focus-Guard-Admin.exe`）皆由 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 直接從公開原始碼自動建置，每個 Release 均附上：
  - [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt) 校驗檔，可在 PowerShell 執行 `Get-FileHash <檔案> -Algorithm SHA256` 核對。
  - **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 內直接提供每個執行檔的 **VirusTotal** 掃描連結。
  - **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 建置來源證明，確保執行檔確實源自本儲存庫的公開原始碼。
- **防毒誤報與 SmartScreen 說明：** 本專案為免費原始碼公開軟體（Source-Available），未購買付費商業數位簽章；且為了精準判斷人為點擊與還原視窗圖層，使用了標準 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`），部分防毒軟體的啟發式掃描可能出現少數誤報或觸發 Windows SmartScreen 提示。如有任何疑慮，歡迎直接檢視完整原始碼，或執行 `.\build.ps1` 於本機自行編譯。
- **Riot Vanguard 相容性：** 堅持 100% 純外部 API 操作——零 DLL 注入、零遊戲記憶體讀寫、不修改任何遊戲檔案，僅呼叫標準 Windows User32/DWM API 與 Riot 官方本機 LCU HTTPS API（`127.0.0.1`），與 Riot Vanguard 完全相容。

> **[前往 GitHub Releases 查看最新版本 VirusTotal 防毒掃描連結與 SHA-256 校驗表 →](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**

---

## 授權與商業合作

- 本專案採用 **[PolyForm Noncommercial 1.0.0](LICENSE)** 授權條款釋出，僅供個人免費使用與學習交流。
- **禁止未授權營利：** 未經作者明確書面許可，嚴禁任何形式的商業使用、轉售、打包收費、內嵌於營利產品或用於任何營利行為。
- **商業合作與授權：** 若有廠商、團隊或開發者對商業合作、授權或客製化整合有興趣，歡迎透過 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 與我聯繫。

---

## 本機編譯方式

<details>
<summary>點擊展開開發者建置指令（.NET 8 SDK）</summary>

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
