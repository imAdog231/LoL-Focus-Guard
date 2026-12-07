<div align="center">

<img src="assets/logo.svg" alt="LoL Focus Guard Logo" width="96" />

<h1>LoL Focus Guard</h1>

<p><strong>Stop League of Legends from stealing focus while preserving your exact window Z-order.</strong></p>

<p>
  <strong>English</strong> ·
  <a href="README.zh-TW.md">繁體中文</a> ·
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
  <img src="assets/btn-download-en.svg" alt="Download Latest Setup (.exe)" width="310" />
</a>

<p>
  <sub>
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Standard</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
    <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases">All Releases</a>
  </sub>
  <br />
  <sub>Admin Mode (Recommended for elevated games/emulators) · Standard Mode (No UAC, standard apps only)</sub>
</p>

</div>

---

## Features

While waiting in queue or during champ select, it's common to play another game on the side, reply to messages, or get other things done—only for the League client to pop over everything and hijack your keyboard focus. LoL Focus Guard is built to keep your workflow uninterrupted:

- **Blocks LoL focus stealing without minimizing**: When queue pops or champ select transitions push LoL to the front, it puts LoL straight back behind whatever window was above it (for example, `Other Game -> Notepad -> LoL` stays behind Notepad), so whatever you're doing stays untouched.
- **Knows when you actually clicked LoL**: Clicking the LoL window, clicking its taskbar icon, or switching with `Alt+Tab` / `Win` passes right through. A click-unlock safeguard prevents you from ever getting locked out if you intentionally click back in.
- **Post-game stats screen auto-allow**: Once a match ends (detected via LCU `EndOfGame` phases or `League of Legends.exe` exiting), Focus Guard temporarily steps aside so the post-game lobby pops up normally, with a customizable countdown timer in the UI.
- **Built-in LCU utilities**: Includes optional match Auto-Accept (with adjustable delay), an ARAM bench priority sniper, and per-champion D/F summoner spell rules. Advanced champ-select helpers are off by default.
- **Trilingual UI & Tray Mode**: Switch between English, Traditional Chinese, and Simplified Chinese live without restarting, minimize to the System Tray, and keep preferences saved automatically in `%LocalAppData%\LoL-Focus-Guard\settings.json`.

---

## How It Works

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard Architecture" width="880" />
</div>

<br />

LoL Focus Guard listens for Windows foreground events and tracks the normal windows stacked above the League client. When `LeagueClientUx.exe` tries to jump to the front on its own, focus is returned to your active window and LoL is placed right back behind its previous layer without minimizing—while local LCU HTTPS API polling handles ready-check auto-accept, post-game exemption, and optional champ-select helpers.

---

## Editions

| Edition | UAC Elevation | Normal Apps (Browser, Discord) | Elevated Games / Emulators | Best For |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recommended)* | `requireAdministrator` | Supported | **Supported** | Playing Admin-elevated games or emulators |
| **Standard Mode** | `asInvoker` (No UAC) | Supported | Blocked (`Win32 Error 5`) | General desktop & non-admin apps |

> [!TIP]
> **Recommended Installer:** Run `LoL-Focus-Guard-Setup.exe` to choose **Admin** or **Standard** mode via radio button, optionally create a desktop shortcut, and enable **Launch at Windows startup (minimized to tray)**.

> [!NOTE]
> **Windows SmartScreen:** Because this source-available project does not use a commercial code-signing certificate, Windows may show a SmartScreen prompt on first launch. Click **More info → Run anyway** to proceed.

---

## Security, Verification & Antivirus

- **Transparent CI Builds & Checksums:** Every release binary (`LoL-Focus-Guard-Setup.exe`, `LoL-Focus-Guard-Standard.exe`, `LoL-Focus-Guard-Admin.exe`) is compiled directly from this public repository by **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** and includes:
  - [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt) for local integrity verification (`Get-FileHash <file> -Algorithm SHA256`).
  - Direct **VirusTotal** scan links for every `.exe` in the **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**.
  - **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** attestations proving the binary was built from this exact commit.
- **Antivirus False Positives & SmartScreen:** This is free, source-available software without a paid commercial code-signing certificate. Because it uses standard Windows APIs (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`) to detect clicks and restore window Z-order, some antivirus engines may occasionally flag it with heuristic false positives. You can inspect the entire source code here or compile it yourself with `.\build.ps1`.
- **Riot Vanguard Compatibility:** 100% external operation—zero DLL injection, zero game memory reading or writing, and no modification of game files. Uses only documented Windows User32/DWM APIs and Riot's official local LCU HTTPS API (`127.0.0.1`).

> **[View Latest VirusTotal Scan Reports & SHA-256 Checksums on GitHub Releases →](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)**

---

## License & Commercial Use

- This project is licensed under the **[PolyForm Noncommercial License 1.0.0](LICENSE)** for personal, free, and educational use.
- **Commercial Use Prohibited:** Without explicit written permission from the author, any commercial use—including selling, reselling, paid bundling, embedding into commercial products, or any profit-making activity—is strictly prohibited.
- **Commercial Licensing & Partnerships:** Interested in commercial licensing, partnerships, or custom integration? Feel free to reach out by opening an issue on [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

---

## Build from Source

<details>
<summary>Click to expand local build instructions (.NET 8 SDK)</summary>

### Prerequisites
- Windows x64 + [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build Both Single-File Editions

```powershell
.\build.ps1
```

Or specify a custom `dotnet.exe` path:

```powershell
.\build.ps1 -DotnetPath "C:\path\to\dotnet.exe"
```

Outputs are generated in `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
