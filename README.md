<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="assets/logo-wordmark-light.svg" />
  <img src="assets/logo-wordmark-dark.svg" alt="LoL AFK2Ready" width="360" />
</picture>

<h1>LoL AFK2Ready</h1>

**Keep League of Legends quietly in the background while you AFK.**
<br />
**Anti-Popup Focus Guard** · **Auto Ready-Check** · **Auto Ban / Pick** · **Auto Spells (D / F)** · **ARAM Auto Swap**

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
  <img src="assets/btn-download-en.svg" alt="Download Latest Installer (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Standard</a>
</sub>
<br />
<sub>Admin supports elevated (UAC) games &amp; emulators · Standard runs without UAC prompts</sub>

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

## Tired of LoL stealing your focus?

Trying to scroll on your phone, watch a video, or play another game while waiting in queue?  
Halfway through a mobile game, the match-found popup yanks you back to desktop;  
right at the best part of a video, your screen gets hijacked;  
or in the middle of a teamfight in another game, LoL's Champ Select window jumps straight to the top—

**Yeah, it's annoying.**

**LoL AFK2Ready** has one simple goal: **keep LoL quietly in the background and handle queue-to-game prep for you.**

<p align="left">
  <img src="https://img.shields.io/badge/100%25%20External-1E293B?style=flat-square" alt="100% External" />
  <img src="https://img.shields.io/badge/Zero%20Memory%20Access-1E293B?style=flat-square" alt="Zero Memory Access" />
  <img src="https://img.shields.io/badge/Vanguard%20Compatible-1E293B?style=flat-square" alt="Vanguard Compatible" />
  <img src="https://img.shields.io/badge/Tray%20Resident-1E293B?style=flat-square" alt="Tray Resident" />
</p>

<p align="center">
  <img src="docs/assets/preview.png" alt="LoL AFK2Ready UI Preview" width="820" />
</p>

<a id="features"></a>
## What Can It Do? (v2.6.6)

- **Anti-Popup Focus Guard**: Sends background `LeagueClientUx.exe` popups right back behind your active window without minimizing. Customize per-phase rules for Summoner's Rift & ARAM (including optional **Loading Screen** and **Post-Game** toggles, off by default), while leaving Home, Lobby, and Queue untouched.
- **Auto Ready-Check**: Automatically accepts match found popups via local LCU API with a configurable `0.0–5.0s` delay.
- **Auto Ban / Pick**: Automatically bans and hovers/locks your priority champions in Summoner's Rift with configurable countdown thresholds and teammate-hover protection.
- **Auto Summoner Spells (D / F)**: Separate ARAM and Summoner's Rift D / F rules per champion or default fallback (automatically filters Smite & Teleport in ARAM).
- **Auto Champion Swap (ARAM Bench Sniper)**: Priority wishlist sniping & instant bench swapping as soon as a wanted champion appears.
- **Extra Utilities**: One-click OP.GG / U.GG multi-search, Restart Client UX, Auto Play Again & Requeue, in-game `F8` Traditional/Simplified IME toggle + bidirectional conversion, Quick Chat (Beta default `F10`), Multi-Profile switching, tree-based export/import, **9 Themes**, and **8 Languages**.

<a id="how-it-works"></a>
## How It Works

<div align="center">
  <img src="docs/architecture.svg" alt="LoL AFK2Ready Architecture" width="880" />
</div>

<br />

- **Z-Order Layer Engine**: Uses `SetWinEventHook`, `SetWindowPos`, and `GetAsyncKeyState` + `WindowFromPoint` to distinguish user clicks / `Alt+Tab` from uninvited background popups.
- **Local LCU HTTPS API (`127.0.0.1`)**: Communicates only with the local League Client to automate ready-check, ban/pick, spells, multi-search, and post-game flow.
- **Zero-Intrusion Design**: No memory reading/writing, no DLL injection, and no game file edits—100% compatible with **Riot Vanguard**.

<a id="editions"></a>
## Editions (Admin vs Standard)

| Edition | UAC Elevation | Standard Windows | Elevated (UAC) Games & Emulators | Best For |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recommended)* | `requireAdministrator` | Supported | **Full Support** | **Playing UAC-elevated games or Android emulators** |
| **Standard Mode** | `asInvoker` (No UAC) | Supported | Cannot push back (`Win32 Error 5`) | Standard-privilege apps without UAC prompts |

> [!TIP]
> **Install & Auto-Launch:** Run `LoL-Focus-Guard-Setup.exe` to install **Admin** or **Standard** mode, and optionally enable **Start with Windows** or **Watch for LoL Client** (`--watch-lol`). Settings are stored locally in `%LocalAppData%\LoL-Focus-Guard\settings.json`.

> [!NOTE]
> **Windows SmartScreen:** This project is free, open-source software without a paid commercial code-signing certificate. Click **More info → Run anyway** if SmartScreen prompts on first launch.

<a id="security"></a>
## Security & Verification

- **Transparent CI Builds**: Every release is built from public source by **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** with [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), VirusTotal links in **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**, and **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Antivirus False Positives**: Single-file .NET 8 packaging and Win32 window APIs can occasionally trigger heuristic flags on minor AV engines; verify SHA-256 hashes or build from source anytime.

<a id="license"></a>
## License

- Released under the **[PolyForm Noncommercial License 1.0.0](LICENSE)** for personal and noncommercial use only.
- **Commercial Use Prohibited**: No resale, paid bundling, or commercial integration without explicit written permission via [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Build from Source

<details>
<summary>Local Build Command (Windows x64 + .NET 8.0 SDK)</summary>

```powershell
.\build.ps1
```

Outputs are generated in `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
