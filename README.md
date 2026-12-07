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
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](LICENSE)

<br />

[**Download Setup (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [Portable Admin](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [Portable Standard](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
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

`Lightweight` · `Clean UI` · `One-Click Setup` · `Quiet Background Guard`

<a id="features"></a>
## Features

- **Blocks LoL focus stealing without minimizing**: When queue pops or champ select transitions push LoL to the front, it puts LoL straight back behind whatever window was above it (`Other Game -> Notepad -> LoL` stays behind Notepad), keeping your active work uninterrupted.
- **Knows when you actually clicked LoL**: Clicking the LoL window, clicking its taskbar icon, or switching with `Alt+Tab` / `Win` passes right through, backed by a click-unlock safeguard so you never get locked out.
- **Post-game stats screen auto-allow**: Once a match ends (via LCU `EndOfGame` phases or `League of Legends.exe` exiting), Focus Guard steps aside so the post-game lobby appears normally, with an adjustable timer in the UI.
- **Built-in LCU utilities**: Optional match Auto-Accept (with adjustable delay), an ARAM bench priority sniper, and per-champion D/F summoner spell rules. Advanced champ-select helpers are off by default.
- **Trilingual UI & Tray Mode**: Switch between English, Traditional Chinese, and Simplified Chinese live without restarting, minimize to the System Tray, and keep preferences saved in `%LocalAppData%\LoL-Focus-Guard\settings.json`.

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
| **Admin Mode** *(Recommended)* | `requireAdministrator` | Supported | **Supported** | Playing UAC-elevated games or emulators |
| **Standard Mode** | `asInvoker` (No UAC) | Supported | Blocked (`Win32 Error 5`) | General desktop & non-admin apps |

> [!TIP]
> **Installer Options:** Run `LoL-Focus-Guard-Setup.exe` to pick **Admin** or **Standard** mode, optionally create a desktop shortcut, and enable **Launch at Windows startup (minimized to tray)**.

> [!NOTE]
> **Windows SmartScreen:** Because this source-available project does not use a commercial code-signing certificate, Windows may show a SmartScreen prompt on first launch. Click **More info → Run anyway** to proceed.

<a id="security"></a>
## Security, Verification & Antivirus

- **Transparent CI Builds & Checksums:** Every release binary is compiled directly from public source by **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** and includes [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **VirusTotal** links in **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**, and **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** attestations.
- **Core Features (Riot Vanguard Safe):** Focus Guard and LCU utilities are 100% external — zero DLL injection, zero game memory reading or writing, zero modification of game files, and zero in-game input simulation.
- **Quick Chat (Experimental, Default OFF):** Disabled by default. Only when manually enabled does it register hotkeys via Windows `RegisterHotKey` (`MOD_NOREPEAT`) and simulate chat input (`SendInput` hardware scancodes) exclusively while `League of Legends.exe` is in the foreground.

<details>
<summary>Why antivirus heuristic false positives can happen & how to verify</summary>

- This is free, source-available software without a paid commercial code-signing certificate.
- Because it uses standard Windows APIs (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`) to detect clicks and restore window Z-order, some antivirus scanners may occasionally flag it with heuristic false positives.
- You can verify file hashes locally with `Get-FileHash <file> -Algorithm SHA256`, review the VirusTotal links on **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**, or compile from source yourself using `.\build.ps1`.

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
