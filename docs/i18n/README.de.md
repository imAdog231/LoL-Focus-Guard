<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Halte League of Legends zuverlässig im Hintergrund.**
<br />
Fokus-Klau blockieren, Fenster-Ebenen bewahren und Match-Checks lokal automatisieren.

<br />

[Funktionen](#features) · [**Download**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Funktionsweise](#how-it-works) · [Editionen](#editions) · [Sicherheit](#security) · [Lizenz](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**Setup herunterladen (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [Portable Admin](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [Portable Standard](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin Mode unterstützt UAC-Spiele & Emulatoren · Standard Mode ohne UAC</sub>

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

**Leichtgewichtig, aufgeräumt, quelloffen.** In der Warteschlange oder Champion-Auswahl will man chatten oder etwas anderes spielen, ohne dass der LoL-Client ständig in den Vordergrund springt.

`Leichtgewichtig` · `Klare UI` · `Ein-Klick-Setup` · `System-Tray`

<a id="features"></a>
## Funktionen

- **Fokus-Klau ohne Minimieren stoppen**: Wenn der LoL-Client bei einem Match-Popup nach vorne springt, wird er direkt hinter das zuvor darüber liegende Fenster zurückgeschoben (z. B. `Anderes Spiel -> Editor -> LoL` bleibt hinter dem Editor), ohne deine Eingaben zu unterbrechen.
- **Erkennt echte Klicks zuverlässig**: Klicks auf LoL, die Taskleiste oder `Alt+Tab` / `Win` werden normal durchgelassen; ein Anti-Lockout-Schutz verhindert versehentliches Aussperren.
- **Automatische Freigabe nach dem Spiel**: Sobald ein Match endet (`EndOfGame` über LCU oder Beenden von `League of Legends.exe`), pausiert der Schutz für eine einstellbare Zeitspanne.
- **Integrierte LCU-Helfer**: Optionales Auto-Accept mit einstellbarer Verzögerung, ARAM-Bank-Prioritätswechsel sowie automatische D/F-Zauberregeln pro Champion (standardmäßig deaktiviert).
- **Mehrsprachige UI & Tray-Modus**: Live-Wechsel zwischen Englisch, Traditionellem und Vereinfachtem Chinesisch ohne Neustart; Einstellungen werden unter `%LocalAppData%\LoL-Focus-Guard\settings.json` gespeichert.

<a id="how-it-works"></a>
## Funktionsweise

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard Architektur" width="880" />
</div>

<br />

Überwacht Windows-Vordergrundereignisse, gibt bei unerwünschtem Fokus-Wechsel durch `LeagueClientUx.exe` den Fokus an dein aktives Fenster zurück und stellt die ursprüngliche Z-Order ohne Minimieren wieder her.

<details>
<summary>Technische Details: Z-Order-Anker, Klickerkennung & LCU-API</summary>

- **Z-Order-Anker**: Speichert reguläre Fenster über `LeagueClientUx.exe` und stellt die Reihenfolge per `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` wieder her.
- **Klickerkennung**: Unterscheidet echte Benutzereingaben (`GetAsyncKeyState` + `WindowFromPoint`) und `Alt+Tab` von automatischen Client-Popups.
- **Lokale LCU-HTTPS-API**: Verbindet ausschließlich lokal zu `127.0.0.1` über Startparameter oder `lockfile`.

</details>

<a id="editions"></a>
## Editionen

| Edition | UAC-Rechte | Normale Apps | Erhöhte Spiele / Emulatoren | Empfohlen für |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Empfohlen)* | `requireAdministrator` | Unterstützt | **Unterstützt** | UAC-Spiele oder Emulatoren mit Admin-Rechten |
| **Standard Mode** | `asInvoker` (Kein UAC) | Unterstützt | Blockiert (`Win32 Error 5`) | Normale Desktop-Anwendungen ohne Admin-Rechte |

> [!TIP]
> **Setup empfohlen:** Mit `LoL-Focus-Guard-Setup.exe` wählst du bequem **Admin** oder **Standard**, legst bei Bedarf eine Desktop-Verknüpfung an und aktivierst den minimierten Autostart im System-Tray.

> [!NOTE]
> **Windows SmartScreen:** Da dieses kostenlose Projekt ohne kommerzielles Code-Signing-Zertifikat signiert ist, erscheint beim ersten Start eventuell ein SmartScreen-Hinweis. Klicke auf **Weitere Informationen → Trotzdem ausführen**.

<a id="security"></a>
## Sicherheit, Verifizierung & Antivirus

- **Transparente Builds:** Jedes Release wird direkt über **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** erstellt und enthält [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **VirusTotal**-Links in den **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** sowie **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**-Nachweise.
- **Kernfunktionen (Riot Vanguard kompatibel):** Focus Guard und LCU-Helfer arbeiten 100 % extern — keine DLL-Injektion, kein Speicherzugriff und keine Eingabesimulation im Spiel.
- **Quick Chat (Experimentell, standardmäßig AUS):** Registriert Hotkeys (`RegisterHotKey`) nur bei manueller Aktivierung und sendet `SendInput`-Scancodes ausschließlich, wenn `League of Legends.exe` im Vordergrund ist.

<details>
<summary>Hinweise zu heuristischen Fehlalarmen & lokaler Prüfung</summary>

- Da kein bezahltes Code-Signing-Zertifikat vorliegt und Standard-Windows-APIs (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`) genutzt werden, können einige Virenscanner gelegentlich heuristische Fehlalarme melden.
- Prüfe Hashes lokal mit `Get-FileHash <Datei> -Algorithm SHA256`, sieh dir die VirusTotal-Berichte unter **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** an oder kompiliere selbst via `.\build.ps1`.

</details>

<a id="license"></a>
## Lizenz & Kommerzielle Nutzung

- Veröffentlicht unter der **[PolyForm Noncommercial 1.0.0](../../LICENSE)**-Lizenz für persönliche, kostenlose und schulische/Forschungszwecke.
- **Kommerzielle Nutzung untersagt:** Ohne ausdrückliche schriftliche Genehmigung des Autors sind Verkauf, Weiterverkauf, kostenpflichtige Bündelung, Einbettung in kommerzielle Produkte oder sonstige gewerbliche Zwecke streng untersagt.
- **Kommerzielle Kooperationen:** Für kommerzielle Lizenzen oder individuelle Integrationen melde dich gerne über [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Selbst kompilieren

<details>
<summary>Lokale Build-Anleitung (.NET 8 SDK)</summary>

```powershell
# Erfordert Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Ausgabe unter `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
