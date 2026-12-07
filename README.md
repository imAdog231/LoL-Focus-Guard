# LoL Focus Guard

**English** | [繁體中文](README.zh-TW.md) | [简体中文](README.zh-CN.md)

A lightweight, non-invasive Windows desktop utility (.NET 8 WPF) that prevents the **League of Legends** client (`LeagueClientUx.exe`) from stealing keyboard focus or jumping over your active windows, **while preserving your exact window Z-order**—plus built-in **LCU Auto-Accept** and **Post-Game Auto-Allow**.

![Architecture Diagram](docs/architecture.svg)

---

## Why LoL Focus Guard?

When queuing for a match or playing another game while League of Legends sits in the background, the LoL client frequently forces itself to the foreground (e.g., ready-check popups, lobby transitions, champion select phases).

Existing workarounds either minimize the LoL client (causing missed visual cues or extra clicks) or block focus crudely without restoring window stacking order. **LoL Focus Guard** solves this cleanly:

- If your window stack is **Layer 1: Other Game → Layer 2: Notepad → Layer 3: LoL Client**, and LoL attempts to steal focus, LoL Focus Guard keeps focus on **Layer 1** and pushes LoL directly back to **Layer 3 (behind Notepad)** without minimizing it.

---

## Features

- **Z-Order Preserving Focus Guard**:
  - Uses `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND`) + `150ms` Z-order anchor polling to record valid normal windows above LoL.
  - Restores focus to your previous foreground window via `AttachThreadInput` + `BringWindowToTop` + `SetForegroundWindow`, and places LoL behind its previous anchor window (`SetWindowPos`).
- **Accurate Human Intent & Anti-Lockout**:
  - Synchronous `GetAsyncKeyState` + `WindowFromPoint` check combined with a `25ms` input intent tracker (`800ms` allowance window) for direct clicks, taskbar clicks, and `Alt+Tab` / `Win` switches.
  - **Anti-Lockout Safeguard**: If you click inside the LoL window within `1500ms` after a block (with a mouse click within `600ms`), Focus Guard treats it as intentional human input and immediately unlocks LoL.
- **Configurable Dual Post-Game Exemption**:
  - **LCU API Detection**: Automatically pauses Focus Guard when `gameflow-phase` enters `WaitingForStats`, `PreEndOfGame`, or `EndOfGame`.
  - **Process Fallback**: Monitors `League of Legends.exe` exit as a secondary trigger.
  - **Custom Duration (`5s` – `120s`, default `15s`)**: Configure how long the post-game exemption window remains active, with a live countdown indicator.
- **LCU Auto-Accept**:
  - Connects to the local LCU HTTPS API (`https://127.0.0.1:<port>`) using `LeagueClientUx.exe` launch arguments or `lockfile`.
  - Configurable delay (`0.0s` – `5.0s`) to automatically accept `/lol-matchmaking/v1/ready-check`.
- **ARAM Bench Auto-Swap & Champion Summoner Spells (Optional, Default OFF)**:
  - Dynamically fetches and locally caches champion & summoner spell lists from `/lol-game-data/assets/v1/champion-summary.json` and `/lol-game-data/assets/v1/summoner-spells.json`.
  - **ARAM Bench Sniper**: Maintain a priority-ordered champion wishlist; automatically swaps from bench (`POST /lol-champ-select/v1/session/bench/swap/{championId}`) when a higher-priority champion appears.
  - **Champion Auto Summoner Spells**: Define per-champion D/F spell rules scoped to All Modes, ARAM Only, or Summoner's Rift (`PATCH /lol-champ-select/v1/session/my-selection`).
- **Sidebar 3-Tab Dark WPF UI & Persistent Settings**:
  - Clean 3-tab navigation (**Focus & Queue**, **ARAM & Spells**, **Live Log**).
  - All preferences, wishlists, and spell rules are persisted automatically to `%LocalAppData%\LoL-Focus-Guard\settings.json`.
  - Color-coded Live Event Log (capped at latest 200 entries) with Clear button, plus System Tray quick menu.

---

## Standard vs. Admin Edition

| Comparison | `LoL-Focus-Guard-Standard.exe` | `LoL-Focus-Guard-Admin.exe` |
| :--- | :--- | :--- |
| **UAC Manifest** | `asInvoker` (No UAC prompt) | `requireAdministrator` (Requests Admin) |
| **Normal Windows (Browser, Notepad, Discord)** | Full focus & Z-order protection | Full focus & Z-order protection |
| **Elevated Windows (Admin games / emulators)** | Cannot restore focus (`Win32 Error 5`) | **Full support** for Admin windows |
| **Recommended For** | General desktop / non-admin apps | Playing Admin-elevated games or emulators |

---

## How It Works & Riot Vanguard Safety

LoL Focus Guard is **100% external** and strictly avoids any invasive techniques:

- **No DLL injection**
- **No game memory reading or writing**
- **No modification of game files**

It relies exclusively on documented **Windows User32/DWM APIs** (`SetWinEventHook`, `SetWindowPos`, `GetAsyncKeyState`) and Riot's official local **LCU HTTPS API** (`127.0.0.1`). It is designed to be fully compatible with **Riot Vanguard**.

---

## Download & Installation

### Option 1: Windows Installer (Recommended)
1. Download **`LoL-Focus-Guard-Setup.exe`** from [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases).
2. Double-click the installer and choose your preferred edition (**Admin Mode (Recommended)** or **Standard Mode**), optional desktop shortcut, and **Launch at Windows startup (minimized to tray)**.
3. Toggle **Focus Guard**, **Auto-Accept**, and **Post-Game Auto-Allow** as needed.

### Option 2: Portable Single-File Executable
Download **`LoL-Focus-Guard-Admin.exe`** or **`LoL-Focus-Guard-Standard.exe`** from [GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases) and run it directly—no installation required.

> **Windows SmartScreen Notice:** Because this open-source project is not signed with a commercial EV code-signing certificate, Windows SmartScreen may show a warning on first launch. Click **More info → Run anyway** to proceed.

4. Close the window to minimize it to the System Tray; right-click the tray icon to toggle features or exit.

---

## Build from Source

### Prerequisites

- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows x64

### Build Both Editions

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

---

## License

[MIT License](LICENSE)
