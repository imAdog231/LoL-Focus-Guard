<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Halte League of Legends im Hintergrund.**
<br />
Blockiere Fokusdiebstahl, bewahre deine Fensterebenen und automatisiere die Warteschlange — lokal.

<br />

[Funktionen](#features) · [**Download**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Funktionsweise](#how-it-works) · [Editionen](#editions) · [Sicherheit](#security) · [Lizenz](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-de.svg" alt="Setup Herunterladen (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Standard</a>
</sub>
<br />
<sub>Admin-Modus unterstützt UAC-Spiele & Emulatoren · Standard-Modus ohne UAC</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <a href="./README.ja.md">日本語</a> ·
  <a href="./README.ko.md">한국어</a> ·
  <a href="./README.es.md">Español</a> ·
  <strong>Deutsch</strong> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**Leichtgewichtig, sauber, quelloffen.** In der Warteschlange zu warten sollte nicht bedeuten, aus Chats, Browser oder anderen Spielen gerissen zu werden.

<p align="left">
  <img src="https://img.shields.io/badge/Lightweight%20Utility-1E293B?style=flat-square" alt="Lightweight Utility" />
  <img src="https://img.shields.io/badge/Low%20Memory-1E293B?style=flat-square" alt="Low Memory" />
  <img src="https://img.shields.io/badge/Zero--Config-1E293B?style=flat-square" alt="Zero-Config" />
  <img src="https://img.shields.io/badge/Tray%20Resident-1E293B?style=flat-square" alt="Tray Resident" />
</p>

<p align="center">
  <img src="../assets/preview.png" alt="LoL Focus Guard UI" width="820" />
</p>

<a id="features"></a>
## Funktionen

- **Nicht-invasiver Z-Order-Fokusschutz**: Wenn Queue-Pop oder Champion-Select LoL in den Vordergrund drängen, wird LoL ohne Minimieren direkt hinter das vorherige Fenster zurückgesetzt (`Anderes Spiel -> Editor -> LoL`). Manuelle Klicks und `Alt+Tab` gehen durch, und nach Spielende pausiert der Schutz automatisch (`8s` Standard, anpassbar).
- **LCU Auto-Accept & Champion-Select-Helfer**: Kommuniziert lokal über `127.0.0.1` HTTPS für Match-Auto-Accept, ARAM-Bank-Prioritätstausch mit visuellem Champion-Picker sowie automatische D/F-Beschwörerzauber pro Champion.
- **9 Themes & 8 Sprachen Live-UI**: Wechsle sofort zwischen 4 minimalistischen Themes (Dunkel, Grau, Hell, Glas) und 5 LoL-Universum-Themes (Schatten, Hextech, Noxus, Freljord, Ionia) sowie 8 UI-Sprachen ohne Neustart.
- **Flexible Startoptionen, verifizierte Updates & anonymisierte Diagnose**: Unterstützt Windows-Autostart, automatischen Start mit dem LoL-Client (`--watch-lol`) und System-Tray-Modus; inklusive SHA-256-verifizierter Auto-Installation, What's New-Dialog und Feedback-Tool mit datenschutzmaskierter Diagnose.
- **Quick-Chat (Experimentell, Standard AUS)**: Isoliert im Bereich Experimentell. Nutzt `RegisterHotKey` und Hardware-Scancode `SendInput` ausschließlich bei aktivem `League of Legends.exe`, wahlweise als Einzelversand oder Toggle-Wiederholung (`≥300ms`).

<details>
<summary>Themes, Startmodi & Einstellungsdatei</summary>

- **9 Themes**: `Dunkel (Dark)`, `Grau (Gray)`, `Hell (Light)`, `Glas (Glass)`, `Schatten (Shadow)`, `Hextech`, `Noxus`, `Freljord` und `Ionia`.
- **Startmodi**: Konfiguriere **Mit Windows starten** (`--minimized`) oder **Automatisch mit LoL-Client starten** (`--watch-lol`) in den Systemeinstellungen.
- **Speicherort**: `%LocalAppData%\LoL-Focus-Guard\settings.json`

</details>

<a id="how-it-works"></a>
## Funktionsweise

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard Architektur" width="880" />
</div>

<br />

Überwacht Vordergrundwechsel über Windows-Hooks, gibt den Fokus bei unbefugtem Fokusdiebstahl durch `LeagueClientUx.exe` an dein aktives Fenster zurück und platziert LoL ohne Minimieren hinter dem vorherigen Anker.

<details>
<summary>Technische Details: Z-Order-Anker, Absichtserkennung & LCU-API</summary>

- **Z-Order-Anker**: Verfolgt reguläre Fenster über `LeagueClientUx.exe` (`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`).
- **Absichtserkennung**: Unterscheidet echte Klicks (`GetAsyncKeyState` + `WindowFromPoint`) und `Alt+Tab` von Client-Popups.
- **Lokale LCU-HTTPS-API**: Verbindet ausschließlich lokal zu `127.0.0.1`.

</details>

<a id="editions"></a>
## Editionen

| Edition | UAC-Rechte | Standard-Apps | Erhöhte Spiele / Emulatoren | Geeignet für |
| :--- | :---: | :---: | :---: | :--- |
| **Admin-Modus** *(Empfohlen)* | `requireAdministrator` | Unterstützt | **Unterstützt** | **Kompatibel mit UAC-erhöhten Spielen & Emulatoren** |
| **Standard-Modus** | `asInvoker` (Kein UAC) | Unterstützt | Blockiert (`Win32 Error 5`) | **Unterstützt einige UAC-erhöhte Spiele/Emulatoren nicht** |

> [!TIP]
> **Installer & Auto-Start:** Starte `LoL-Focus-Guard-Setup.exe`, wähle **Admin** oder **Standard** und erstelle Verknüpfungen oder den Windows-Autostart. Weitere Optionen findest du in den Systemeinstellungen der App.

> [!NOTE]
> **Windows SmartScreen:** Da kein kommerzielles Code-Signing-Zertifikat verwendet wird, erscheint beim ersten Start ggf. SmartScreen. Klicke auf **Weitere Informationen → Trotzdem ausführen**.

<a id="security"></a>
## Sicherheit, Verifizierung & Antivirus

- **Transparente CI-Builds:** Alle Binaries werden von **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** aus öffentlichem Quellcode erstellt und enthalten [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **VirusTotal**-Links sowie **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Kernfunktionen (Riot Vanguard Safe):** 100% extern — keine DLL-Injektion, kein Speicherzugriff, keine Änderung von Spieldateien.
- **Experimentelle Funktionen (Standard AUS):** Quick-Chat (`RegisterHotKey` + `SendInput`) ist im Bereich **Experimentell** isoliert und nur bei aktivem `League of Legends.exe` nutzbar.

<details>
<summary>Warum VirusTotal 1/68 heuristische Fehlalarme (z. B. Bkav Pro) zeigen kann</summary>

- Da dies kostenlose Software ohne bezahltes Code-Signing-Zertifikat ist und **.NET 8 Single-File-Packaging** sowie Standard-**Win32-Fenster-APIs** (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`) nutzt, kann ein einzelner Nischen-Scanner auf VirusTotal (wie **Bkav Pro**, `1/68`) einen heuristischen Fehlalarm melden, während alle großen Tier-1-Scanner sauber bleiben.
- Prüfe Hashes lokal mit `Get-FileHash <Datei> -Algorithm SHA256` oder kompiliere selbst mit `.\build.ps1`.

</details>

<a id="license"></a>
## Lizenz & Kommerzielle Nutzung

- Lizenziert unter **[PolyForm Noncommercial License 1.0.0](../../LICENSE)** für persönliche und nicht-kommerzielle Nutzung.
- **Kommerzielle Nutzung untersagt:** Verkauf, Weiterverkauf oder Einbindung in kommerzielle Produkte ohne schriftliche Genehmigung ist verboten.
- **Partnerschaften:** Kontakt über [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Aus Quellcode kompilieren

<details>
<summary>Lokale Build-Anleitung (.NET 8 SDK)</summary>

```powershell
# Erfordert Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Ausgaben in `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
