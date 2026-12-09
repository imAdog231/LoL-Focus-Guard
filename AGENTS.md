# LoL AFK2Ready — Agent Rules

## 1. Brand & Compatibility
- **Display Brand**: `LoL AFK2Ready` (Repo: `LoL-AFK2Ready`).
- **Compatibility**: Keep existing C# namespaces (`LoLFocusGuard.*`), executable names (`LoL-Focus-Guard*.exe`), scheduled task names, and local paths (`%LocalAppData%\LoL-Focus-Guard`, `%ProgramFiles%\LoL Focus Guard`, `%AppData%\LoL-AFK2Ready\`) backward-compatible.

## 2. Local-First Workflow (Default)
- **Local Changes Only by Default**: When code, XAML, themes, localization, or build scripts are modified, apply changes **locally first**, build and verify locally, and update the local installation if requested—**do NOT run `git push`, create Git tags, or upload to GitHub Releases** unless the user explicitly asks to push or release.
- **Local Update Scripts**:
  - `Update-Local-Admin.cmd` (UAC, updates `%ProgramFiles%\LoL Focus Guard`).
  - `Update-Local-Standard.cmd` (no UAC, updates `%LocalAppData%\LoL-Focus-Guard-Standard`).
  - `scripts\build-channel.ps1` (`-Channel beta` / `-Channel dev` to build channel `.zip` and `SHA256SUMS.txt` into `dist/`; use `C:\Program Files\Inno Setup 7\ISCC.exe` when building `Setup.exe`).
- **Docs-Only Edits**: Changes limited to `README.md`, `docs/i18n/*`, images/SVGs, `LICENSE`, or rule files (`AGENTS.md`, `.agent/rules/*`) never bump versions or trigger builds/releases.

## 3. Versioning & Release (Only When Explicitly Requested)
- **SemVer**:
  - **Minor (`X.(Y+1).0`)**: New feature tabs/modules, major new settings, behavior changes, or cross-module updates.
  - **Patch (`X.Y.(Z+1)`)**: Bug fixes, text/default tweaks, build adjustments, or minor fixes without changing existing feature behavior.
- **Release Steps (Only on Explicit Request)**:
  1. Report the change scope and bump reason (`Minor` / `Patch`) first.
  2. Sync version numbers across `.csproj`, `installer/setup.iss`, channel manifests (`channels/*.json`), and `SHA256SUMS.txt`, then build and verify binaries (including `Setup.exe` via `ISCC.exe` if available).
  3. Write English-only Release Notes (`docs/releases/vX.Y.Z.md`).
  4. Commit, push to `main`, create/push the tag (`vX.Y.Z`), create/update the GitHub Release, and upload assets with `gh release upload --clobber`.

## 4. Channel & UI Rules
- **No Dev Leakage in Public/Beta Changelogs**: Release notes (`docs/releases/*.md`), GitHub Release bodies, `channels/beta.json`, `channels/dev.json` highlights, and update dialogs must **never** expose `Dev`-only features or `(Dev only)` labels; only include `Stable` and `Beta` items, and keep localized highlights (`releaseNotesI18n` / `channelHighlightsI18n`) in sync with `en-US` fallback.
- **Channel Unlock & Security**: Keep hidden 5-click `VersionLabel` unlock (`ChannelUnlockDialog`, salted SHA-256) and DPAPI `UnlockedChannelToken` intact; never expose unlock prompts to untouched `stable` users.
- **Navigation, Themes & Layout**: Keep `即時事件記錄` (`NavLogTab`) pinned as the last item in the main navigation group; keep settings export/import solely in `系統設定`; use high-contrast `{DynamicResource AccentSelectedText}` on sidebar group headers; preserve existing themes alongside newly added themes such as `奶龍 (Nailoong)` (all channels) and `尼龍 (Ni-loong)` (`beta`/`dev` channels only, falling back to `Dark` on `stable`); in `zh-TW`, show `熱鍵發話` on `stable` and `一鍵摳字` on `beta`/`dev`.
- **Diagnostics Sanitization**: Always attach `Channel`, `Version`, `Edition`, and `Language` in feedback/diagnostic reports and sanitize local paths/usernames via `SanitizeText`.
