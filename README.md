<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="assets/logo-wordmark-light.svg" />
  <img src="assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Keep League of Legends in the background.**
<br />
Block focus stealing, preserve your window layers, and automate queue checks — locally.

<br />

[Features](#features) · [**Download**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [How It Works](#how-it-works) · [Editions](#editions) · [Security](#security) · [License](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="assets/btn-download-en.svg" alt="Download Latest Setup (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Standard</a>
</sub>
<br />
<sub>Admin Mode supports UAC games & emulators · Standard Mode requires no UAC</sub>

<br /><br />

<sub>
  <strong>English</strong> ·
  <a href="docs/i18n/README.zh-TW.md">繁體中文</a> ·
  <a href="docs/i18n/README.zh-CN.md">简体中文</a> ·
  <a href="docs/i18n/README.ja.md">日本語</a> ·
  <a href="docs/i18n/README.ko.md">한국어</a> ·
  <a href="docs/i18n/README.es.md">Español</a> ·
  <a href="docs/i18n/README.de.md">Deutsch</a> ·
  <a href="docs/i18n/README.fr.md">Français</a>
</sub>

</div>

---

**Lightweight, clean, source-available.** Waiting in queue shouldn't mean getting yanked out of your messages, browser, or mobile game every time the League client decides to jump to the front.

<p align="left">
  <img src="https://img.shields.io/badge/Lightweight%20Utility-1E293B?style=flat-square" alt="Lightweight Utility" />
  <img src="https://img.shields.io/badge/Low%20Memory-1E293B?style=flat-square" alt="Low Memory" />
  <img src="https://img.shields.io/badge/Zero--Config-1E293B?style=flat-square" alt="Zero-Config" />
  <img src="https://img.shields.io/badge/Tray%20Resident-1E293B?style=flat-square" alt="Tray Resident" />
</p>

<p align="center">
  <img src="docs/assets/preview.png" alt="LoL Focus Guard UI" width="820" />
</p>

<a id="features"></a>
## Features

- **Non-invasive Z-order focus guard**: When queue pops or champ select transitions push LoL to the front, it puts LoL straight back behind whatever window was above it (`Other Game -> Notepad -> LoL` stays behind Notepad) without minimizing. Manual clicks on LoL and `Alt+Tab` switches pass right through with click-unlock protection, and post-game screens auto-allow cleanly (default `8s`, configurable).
- **LCU auto-accept & champ-select utilities**: Communicates strictly over local `127.0.0.1` HTTPS for Ready-Check auto-accept (adjustable delay), ARAM bench priority sniper with a visual champion/role picker, and per-champion D/F summoner spell rules across All Modes, ARAM, or Summoner's Rift.
- **9 built-in themes & 8-language live UI**: Switch live without restarting between 4 minimalist themes (Dark, Gray, Light, Glass) and 5 League universe themes (Shadow Isles, Hextech, Noxus, Freljord, Ionia), across English, Traditional Chinese, Simplified Chinese, Japanese, Korean, Spanish, German, and French.
- **Flexible startup, verified updates & privacy-masked diagnostics**: Supports Start with Windows, Auto-launch with LoL Client (`--watch-lol`), and Minimize to System Tray. Includes SHA-256 verified auto-updates, What's New dialog, and a built-in Feedback & Bug Report dialog with privacy-masked diagnostics.
- **Quick Chat (Experimental, default OFF)**: Isolated under the Experimental section. Uses `RegisterHotKey` and hardware-scancode `SendInput` exclusively while `League of Legends.exe` is in the foreground, supporting both Single Send and Toggle Repeat (`≥300ms`) with live status indicators.

<details>
<summary>Theme presets, startup modes & settings persistence</summary>

- **Themes**: `Dark`, `Gray`, `Light`, `Glass` (Windows 11/10 Acrylic frosted glass), `Shadow` (Shadow Isles), `Hextech`, `Noxus`, `Freljord`, and `Ionia`.
- **Startup Modes**: Choose between **Start with Windows** (`--minimized`) and **Auto-launch with LoL Client** (`--watch-lol`, wakes automatically when `LeagueClientUx.exe` starts).
- **Persistence**: All preferences are stored locally in `%LocalAppData%\LoL-Focus-Guard\settings.json`.
- **Release Channels**: Supports 3-tier progressive channels (`stable`, `beta`, `dev`) with `--channel <stable|beta|dev>` CLI override and isolated `settings.beta.json` / `settings.dev.json`.

</details>

<a id="how-it-works"></a>
## How It Works

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard Architecture" width="880" />
</div>

<br />

LoL Focus Guard watches foreground window changes via Windows hooks, restores focus to your active window when `LeagueClientUx.exe` steals focus unprompted, and places LoL back behind its previous Z-order anchor without minimizing.

<details>
<summary>Technical details: Z-order anchoring, intent detection & LCU integration</summary>

- **Z-Order Anchoring**: Tracks valid non-topmost windows above `LeagueClientUx.exe` (`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`).
- **Intent Detection**: Distinguishes real user clicks (`GetAsyncKeyState` + `WindowFromPoint`) and `Alt+Tab` / taskbar switches from automated client popups.
- **Local LCU HTTPS API**: Connects strictly to `127.0.0.1` using `LeagueClientUx.exe` arguments or `lockfile` for ready-check accept, post-game phase detection, and optional champ-select actions.

</details>

<a id="editions"></a>
## Editions

| Edition | UAC Elevation | Standard Apps | Elevated Games / Emulators | Best For |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recommended)* | `requireAdministrator` | Supported | **Supported** | **Compatible with UAC-elevated games & emulators** |
| **Standard Mode** | `asInvoker` (No UAC) | Supported | Blocked (`Win32 Error 5`) | **Does not support some UAC-elevated games / emulators** |

> [!TIP]
> **Installer & Auto-Launch:** Run `LoL-Focus-Guard-Setup.exe` to pick **Admin** or **Standard** mode and optionally create Desktop / Start Menu shortcuts or enable **Start with Windows**. Inside System Settings, you can also enable **Auto-launch with LoL Client** (`--watch-lol`).

> [!NOTE]
> **Windows SmartScreen:** Because this source-available project does not use a commercial code-signing certificate, Windows may show a SmartScreen prompt on first launch. Click **More info → Run anyway** to proceed.

<a id="security"></a>
## Security, Verification & Antivirus

- **Transparent CI Builds & Checksums:** Every release binary is compiled directly from public source by **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** and includes [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **VirusTotal** links in **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**, and **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** attestations.
- **Core Features (Riot Vanguard Safe):** Focus Guard and LCU utilities are 100% external — zero DLL injection, zero game memory reading or writing, zero modification of game files, and zero in-game input simulation.
- **Experimental Features (Default OFF):** Quick Chat (`RegisterHotKey` + hardware-scancode `SendInput`) is isolated in the **Experimental** section and disabled by default, activating only while `League of Legends.exe` is in the foreground.

<details>
<summary>Why VirusTotal may show 1/68 heuristic false positives (e.g. Bkav Pro) & how to verify</summary>

- This is free, source-available software without a paid commercial code-signing certificate.
- Because the portable builds use **.NET 8 single-file packaging** and standard **Win32 window APIs** (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`), an occasional obscure antivirus engine on VirusTotal (such as **Bkav Pro**, `1/68`) may trigger a generic heuristic false positive, while all mainstream Tier-1 antivirus engines pass cleanly.
- You can verify file hashes locally with `Get-FileHash <file> -Algorithm SHA256`, inspect the VirusTotal links on **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**, or compile from source yourself using `.\build.ps1`.

</details>

<a id="license"></a>
## License & Commercial Use

- Licensed under the **[PolyForm Noncommercial License 1.0.0](LICENSE)** for personal, free, and educational use.
- **Commercial Use Prohibited:** Without explicit written permission from the author, any commercial use — including selling, reselling, paid bundling, embedding into commercial products, or any profit-making activity — is strictly prohibited.
- **Commercial Partnerships:** Interested in commercial licensing or custom integration? Reach out via [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Build from Source

<details>
<summary>Local build instructions (.NET 8 SDK)</summary>

```powershell
# Requires Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Outputs are generated in `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
