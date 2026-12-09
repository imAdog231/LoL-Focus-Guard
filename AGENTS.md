# LoL AFK2Ready — Agent & Release Rules

## Brand & Compatibility Note

- **Display Brand**: **`LoL AFK2Ready`** (GitHub Repository: `LoL-AFK2Ready`) — 人在掛機也能秒就緒的英雄聯盟純外部對局輔助工具（主打防 LOL 強制彈窗、自動選角、自動接受）。
- **Backward Compatibility**: Preserve existing C# namespaces (`LoLFocusGuard.*`), assembly/executable names (`LoL-Focus-Guard*.exe`), scheduled task names, and local settings/install paths (`%LocalAppData%\LoL-Focus-Guard`, `%ProgramFiles%\LoL Focus Guard`) so in-place updates and user settings remain 100% compatible.

## Release & Versioning Rules

1. **No Automatic Tagging or Releasing Without Explicit User Request**
   - Routine code edits, bug fixes, refactoring, and documentation updates must **only** be committed and pushed to `main`.
   - Never create a Git tag (`git tag v*`) or publish a GitHub Release unless the user explicitly instructs you to release a new version.

2. **Docs-Only Changes Never Bump Versions**
   - Modifying only `README.md`, `docs/i18n/*`, images/SVGs, `LICENSE`, or rule files (`AGENTS.md`, `.agent/rules/*`)—without changing the compiled `.exe` binaries—must **never** bump version numbers or create a new Release.

3. **Semantic Versioning (SemVer)**
   - **`v1.0.x` (Patch)**: Bug fixes, UI text or layout tweaks, and in-app translation improvements.
   - **`v1.x.0` (Minor)**: New features (e.g., new LCU modules) that remain backward-compatible with existing settings.
   - **`vX.0.0` (Major)**: Architectural rewrites or breaking changes to `settings.json`.
   - **Auto-Bump Criteria on Release / Packaging**:
     - **Minor (`X.(Y+1).0`)**: Adding new feature tabs/modules, significant new settings, changing existing behavior, or cross-module updates.
     - **Patch (`X.Y.(Z+1)`)**: Single bug fix, text/default value tweak, build script adjustment, or minor fix that does not alter existing feature behavior.
     - **Sync & Publish**: When bumping, always sync version constants across `.csproj` / `setup.iss`, corresponding channel manifests (`channels/*.json`), and `SHA256SUMS.txt`, rebuild `Setup.exe` with `C:\Program Files\Inno Setup 7\ISCC.exe` when available, summarize the change scope and bump reason (Minor/Patch) to the user before committing, pushing, tagging/creating the Release, and uploading with `gh release upload --clobber`.

4. **Mandatory Version Sync Before Tagging**
   - When the user explicitly requests a new release (e.g., `v1.0.1`), **before** creating any Git tag:
     1. Sync `<Version>`, `<AssemblyVersion>`, and `<FileVersion>` in `src/LoLFocusGuard/LoLFocusGuard.csproj`.
     2. Sync the fallback `MyAppVersion` (`AppVersion`) in `installer/setup.iss`.
     3. Run `.\build.ps1` and verify both `LoL-Focus-Guard-Standard.exe` and `LoL-Focus-Guard-Admin.exe` compile with 0 errors.
     4. Commit and push the version bump to `main`.
     5. Only then create and push the corresponding Git tag (`git tag vX.Y.Z; git push origin vX.Y.Z`) to trigger GitHub Actions.

5. **Release Notes / What's New Standard (English Only)**
   - Every release must include clear, bulleted Release Notes (`docs/releases/vX.Y.Z.md`) listing all new features, improvements, and bug fixes.
   - Release Notes must be written **in English only** so they are concise, consistent, and universally readable on GitHub Releases.

6. **Current Baseline Version**
   - **`v2.7.0`**（`stable` 顯示 `v2.7.0`、`beta` 顯示 `v2.7.0-beta`、`dev` 顯示 `v2.7.0-dev`；同步於 `LoLFocusGuard.csproj`、`LoLFocusGuard.Updater.csproj`、`installer/setup.iss` 與 `channels/{beta,dev}.json`；新增「其他功能」分頁與「廁所環節」自動暫離／定時重連模組，設定路徑獨立至 `%AppData%\LoL-AFK2Ready\` 並採逐欄位安全合併機制，強化「自動按讚與舉報」陣營交集過濾、清單與選角彈窗全選、`隨機` 舉報原因與「遇到簡體 ID 自動檢舉」）。

7. **Changelog & Release Notes Channel Isolation (No Dev-Only Content)**
   - **任何公開或半公開的更新日誌、GitHub Release Notes（`docs/releases/*.md` 與線上 Release 內文）、`channels/beta.json`、`channels/dev.json` 的更新亮點清單（`channelHighlights` / `releaseNotes`），以及更新視窗的「本通道新增／解鎖功能」列表，嚴禁出現任何 `Dev` 專屬功能或 `(Dev only)`／`dev` 通道字樣**（例如 `dev.sandbox`、`dev.channel-matrix`、`dev.auto-transfer-owner`、`Channel Feature Matrix`、`Auto Transfer Ownership`）。
   - 日誌與發版說明僅允許列出 **`Stable` 與 `Beta` 層級**的更新內容（`Beta` 搶先體驗功能可正常寫入日誌）。
   - **多語系同步規範**：每次更新 `channels/beta.json` 與 `channels/dev.json` 的更新亮點與摘要時，**必須同步維護 `releaseNotesI18n` 與 `channelHighlightsI18n` 的全 8 國 UI 語系**（`zh-TW`、`zh-CN`、`en-US`、`ja-JP`、`ko-KR`、`es-ES`、`de-DE`、`fr-FR`，可另含 `vi-VN`、`th-TH`），並保留英文 `en-US` 回退與舊版純字串／陣列欄位向後相容。

## UI Theme Naming Convention

All theme dropdown labels (`Strings.*.xaml`) and README theme lists (`README.md`, `docs/i18n/*`) must follow the canonical naming format below—never revert the 4 base themes to `深邃黑`, `石墨灰`, `純淨白`/`纯净白`, or `毛玻璃`:

1. `黑（Dark）`
2. `灰（Gray）`
3. `白（Light）`
4. `玻璃（Glass）`
5. `暗影島（Shadow）` (`暗影岛（Shadow）` in `zh-CN`)
6. `海克斯（Hextech）`
7. `諾克薩斯（Noxus）` (`诺克萨斯（Noxus）` in `zh-CN`)
8. `極地（Freljord）` (`极地（Freljord）` in `zh-CN`)
9. `愛歐尼亞（Ionia）` (`艾欧尼亚（Ionia）` in `zh-CN`)

Non-Chinese locales (`en-US`, `ja-JP`, `ko-KR`, `es-ES`, `de-DE`, `fr-FR`) must keep concise single-word localized names paired with `(English)` (except `en-US`, which uses the English name directly).

## Post-Edit Local Update Workflow

### 每次修改程式碼／介面後的自動本機更新流程
- 只要在本專案中修改了任何程式碼、XAML 介面、主題資源、語系檔或建置腳本，在完成編譯驗證並 Commit、Push 至 `main` 之後，**最後一步必須自動執行專案根目錄的 `Update-Local-Admin.cmd`**（例如透過 `cmd /c start "" "Update-Local-Admin.cmd"` 啟動，讓系統跳出 UAC 確認後自動完成本機版本覆蓋、5 秒倒數關閉並重開新版程式）。
- 若本次僅修改純文字文件（如 `README.md`、`AGENTS.md`）且未動到程式與建置產物，則可跳過執行 `Update-Local-Admin.cmd`。
- 維持「未經明確指示絕不建立 Git Tag 或發布 GitHub Release」的原則。

### 本機更新與通道打包腳本清單
- `Update-Local-Admin.cmd`：以 UAC 提權呼叫 `scripts\update-local.ps1 -Edition Admin`，覆蓋更新 `%ProgramFiles%\LoL Focus Guard` 並於 5 秒倒數後自動關閉。
- `Update-Local-Standard.cmd`：免 UAC 呼叫 `scripts\update-local.ps1 -Edition Standard`，覆蓋更新 `%LocalAppData%\LoL-Focus-Guard-Standard` 並於 5 秒倒數後自動關閉，方便切換測試標準模式與管理員模式。
- `scripts\build-channel.ps1`：支援 `-Channel beta` / `-Channel dev`，自動編譯並打包對應通道 `.zip` 與 `SHA256SUMS.txt` 至 `dist/`（三層漸進通道架構：`dev` → `beta` → `stable`）。

### FeatureFlags 通道功能分配規範
- **`stable`（一般版）**：核心功能（防搶焦點，含召喚峽谷三階段細分：預選／Ban 角／選角鎖定；自動接受、結算放行／再來一局／自動列隊；「搶角與技能」採「單中區 ARAM／峽谷區 Summoner's Rift」切換分頁，提供 ARAM 搶角與專屬 D / F 召喚師技能、召喚峽谷自動 Ban 角／自動選喜好英雄與倒數鎖定／D / F 召喚師技能自動切換，以及選角聊天欄本地黃色系統通知；選角大廳一鍵多人戰績速查 OP.GG / U.GG 同時支援單中與峽谷對局；左側「功能導覽」獨立分頁「繁簡切換（僅支援 Windows 預設輸入法）」與「自動按讚」；一鍵摳字／熱鍵發話、一般權限提示與中文介面下之「發送前自動轉為簡體中文」；頂部「重啟客戶端介面（Restart UX）」）。
- **`beta`（測試版，包含全部 `stable` 功能）**：
  - `beta.early-access`：搶先體驗與純 C# 原地 Rename-and-Swap 免 UAC Zip 一鍵自動更新（若目前位於 `Program Files` 等受保護目錄，自動遷移至 `%LocalAppData%\LoL-AFK2Ready-Beta` 或 `%LocalAppData%\LoL-AFK2Ready-Dev` 並接續完成更新，無外部 `.bat`／`.cmd`／PowerShell 腳本）。
  - `beta.random-quote-pool`：一鍵摳字隨機語錄池。
  - `beta.champselect-auto-chat`：選角大廳自動發話（支援延遲毫秒與防重複送出）。
  - `beta.postgame-honor-report`：於左側導覽列「功能導覽」將「自動按讚」升級顯示為「自動按讚與舉報」，解鎖「結算自動舉報」卡片（支援指定召喚師／指定敵方英雄／一鍵檢舉所有敵方玩家與「每場生效／單場生效」模式切換；`stable` 版僅顯示並執行「自動按讚」）。
  - 預設 `F10` 一鍵切換無限連發 `?`（`ToggleRepeat`、`300ms` 間隔，按一下啟動、再按一下暫停）。
- **`dev`（開發版，包含全部 `stable` + `beta` 功能）**：
  - `dev.sandbox`：Dev 通道實驗沙盒。
  - `dev.channel-matrix`：「系統設定」內的各版本通道功能對照面板（`stable` 隱藏；`beta` 僅顯示 `Stable` / `Beta` 兩欄並嚴格過濾隱藏所有 `Dev` 欄位、徽章與專屬功能；`dev` 完整顯示 `Stable` / `Beta` / `Dev` 三欄與全部項目）。
  - `dev.auto-transfer-owner`：自動轉交房主（僅 `dev` 通道可見與啟用；支援轉交第一位或隨機其他成員，轉交後暫停本機自動列隊）。

### 通道解鎖與介面佈局規範
- **純隱藏密語觸發與持久化雙向切換**：從未解鎖過 `beta` 或 `dev` 的純 `stable` 正式版使用者，「系統設定」頁面**不得**顯示任何測試通道或解鎖輸入框；僅能透過連點左下角版本號標籤（`VersionLabel`）5 下開啟 `ChannelUnlockDialog`（加鹽 SHA-256 雜湊比對：`-beta` 解鎖 `beta`、`-dev` 解鎖 `dev`，程式碼不留明文暗號）。成功解鎖後，最高解鎖資格與啟用通道皆以 Windows DPAPI（`ProtectedData` / `CurrentUser`）加密簽章儲存於 `UnlockedChannelToken`（不隨設定檔匯出／匯入外洩，若偵測竄改則自動降級回 `stable`），之後無論處於 `stable`、`beta` 或 `dev` 皆可在「系統設定」自由雙向切換而無需重複輸入密語。
- **功能卡片通道徽章動態遮罩規範**：所有標示測試層級功能卡片的通道徽章（`Str_BetaBadge`）必須依當前通道與解鎖權限動態呈現——當目前處於 `beta` 通道且未解鎖 `dev` 權限時，全 8 國語系皆僅顯示純 `Beta`，嚴禁出現 `Beta / Dev` 或任何 `Dev` 字樣；僅於 `dev` 通道（或已解鎖 `dev` 最高權限）時維持顯示 `Beta / Dev`，`Dev` 專屬功能卡片則維持顯示 `Dev`。
- **功能導覽「即時事件記錄」固定置底規範**：左側「功能導覽」分組中的「即時事件記錄（`NavLogTab`）」必須永遠固定在該分組最底部（最後一個項目）；日後每次新增功能導覽分頁時，一律插入於「即時事件記錄」上方，嚴禁排在其後方。
- **單一匯出／匯入入口**：「設定檔匯出與匯入」卡片僅保留於「系統設定」分頁，頂部 Header 列專注於主題、語言與 LoL／LCU 狀態。
- **側邊欄分組小標視覺規範**：左側導覽欄分組標題（`Str_NavHeader`、`Str_NavExperimental`、`Str_NavSystemHeader`）一律使用主題高對比強調色 `{DynamicResource AccentSelectedText}`（`FontWeight="Bold"`）以確保全 9 套主題下清晰可辨。
- **繁體中文（`zh-TW`）熱鍵發話命名規範**：功能本身在全通道皆正常運作，僅於繁體中文介面依目前通道動態切換顯示名稱——`stable` 正式版一律顯示通用名稱「熱鍵發話」（不出現「一鍵摳字」），切換至 `beta` 或 `dev` 通道後即時顯示為「一鍵摳字」。
- **雙模式快捷鍵設定規範**：熱鍵發話、隨機語錄池與「繁簡切換（僅支援 Windows 預設輸入法）」採用「原有常用按鍵下拉快選」與「互動式快捷鍵錄製（`HotkeyRecorderBox`）」雙模式並存設計，支援 `Ctrl`／`Alt`／`Shift`／`Win` 修飾鍵組合、`F1`～`F24`、數字小鍵盤（`NumPad0`～`NumPad9` 與運算符號）及導覽／特殊鍵（`Insert`、`Delete`、`Home`、`End`、`PageUp`、`PageDown`、`Pause`、`ScrollLock`、`~` 等），支援 `Esc` 取消與 `Backspace`／清除鍵重設，禁止單獨修飾鍵、`Enter`、`Esc` 與系統保留組合，並透過 `RegisterHotKey` 搭配 `Modifiers` + `VirtualKey` 註冊且向後相容舊版單鍵設定。
- **問題回報環境資訊規範**：`FeedbackDialog` 與 `DiagnosticsService.BuildFullReportText` 一律自動附加目前 `Channel`、`Version`、`Edition`（Standard／Admin）與 `Language`（即使未勾選完整系統診斷日誌亦會附加），且一律經 `SanitizeText` 過濾本機路徑與個人使用者名稱。
