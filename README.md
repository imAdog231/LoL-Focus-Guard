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
  <img src="https://img.shields.io/github/license/imAdog231/LoL-Focus-Guard?style=flat-square&color=3FB950" alt="MIT License" />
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
</p>

</div>

---

## ✨ Features

<table>
  <tr>
    <td width="50%" valign="top">
      <h3>🛡️ Z-Order Focus Guard</h3>
      <p>Intercepts background focus steals from <code>LeagueClientUx.exe</code> and pushes LoL back behind its previous window layer—<strong>without minimizing it</strong>. Includes 25ms human-intent detection and a 1500ms anti-lockout click safeguard.</p>
    </td>
    <td width="50%" valign="top">
      <h3>⚡ LCU Auto-Accept</h3>
      <p>Connects locally to Riot's HTTPS LCU API and automatically accepts matchmaking ready-checks with a customizable <code>0.0s – 5.0s</code> delay.</p>
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <h3>🏁 Post-Game Auto-Allow</h3>
      <p>Automatically pauses protection when a match ends (via LCU <code>EndOfGame</code> phase or <code>League of Legends.exe</code> exit) with a configurable <code>5s – 120s</code> countdown timer.</p>
    </td>
    <td width="50%" valign="top">
      <h3>🎲 ARAM Sniper &amp; Auto-Spells</h3>
      <p><em>Optional (default OFF):</em> Priority-ordered ARAM bench auto-swap and per-champion D/F summoner spell rules, plus a 3-tab dark WPF UI &amp; System Tray menu.</p>
    </td>
  </tr>
</table>

---

## 📦 Editions & Download

| Edition | UAC Elevation | Normal Apps (Browser, Discord) | Elevated Games / Emulators | Best For |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recommended)* | `requireAdministrator` | ✅ Full Protection | ✅ **Full Protection** | Playing Admin-elevated games or emulators |
| **Standard Mode** | `asInvoker` (No UAC) | ✅ Full Protection | ❌ Blocked (`Win32 Error 5`) | General desktop & non-admin apps |

> [!TIP]
> **Recommended Installer:** Run `LoL-Focus-Guard-Setup.exe` to choose **Admin** or **Standard** mode via radio button, optionally create a desktop shortcut, and enable **Launch at Windows startup (minimized to tray)**. All settings are saved automatically in `%LocalAppData%\LoL-Focus-Guard\settings.json`.

> [!NOTE]
> **Windows SmartScreen:** Because this open-source project does not use a commercial EV code-signing certificate, Windows may show a SmartScreen prompt on first launch. Click **More info → Run anyway** to proceed.

---

## ⚙️ How It Works & Riot Vanguard Safety

<div align="center">
  <img src="docs/architecture.svg" alt="LoL Focus Guard Architecture" width="880" />
</div>

<br />

---

## 🔒 Security, Verification & Antivirus

- **Transparent CI Builds & Checksums:** Every release binary (`LoL-Focus-Guard-Setup.exe`, `LoL-Focus-Guard-Standard.exe`, `LoL-Focus-Guard-Admin.exe`) is compiled directly from this public repository by **GitHub Actions** and includes:
  - `SHA256SUMS.txt` for local integrity verification (`Get-FileHash <file> -Algorithm SHA256`).
  - Direct **VirusTotal** scan links for every `.exe` in the Release Notes.
  - **GitHub Build Provenance** attestations proving the binary was built from this exact commit.
- **Antivirus False Positives & SmartScreen:** This is a free, open-source project without a paid commercial code-signing certificate. To detect human clicks and restore window Z-order accurately, it uses standard Windows APIs (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`), which may occasionally trigger heuristic false positives in some antivirus scanners or Windows SmartScreen. You are encouraged to inspect the full source code or compile locally via `.\build.ps1`.
- **Riot Vanguard Compatibility:** **100% external** operation—**zero DLL injection**, **zero game memory reading or writing**, and **no modification of game files**. Uses only documented Windows User32/DWM APIs and Riot's official local **LCU HTTPS API** (`127.0.0.1`).

---

## 🛠️ Build from Source

<details>
<summary>Click to expand developer build instructions (.NET 8 SDK)</summary>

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

---

## 📄 License

Released under the [MIT License](LICENSE).
