<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Gardez League of Legends en arrière-plan.**
<br />
Bloquez les vols de focus, préservez l'ordre de vos fenêtres et automatisez la file — localement.

<br />

[Fonctionnalités](#features) · [**Télécharger**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Fonctionnement](#how-it-works) · [Éditions](#editions) · [Sécurité](#security) · [Licence](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-fr.svg" alt="Télécharger l'Installateur (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Standard</a>
</sub>
<br />
<sub>Mode Admin compatible jeux/émulateurs UAC · Mode Standard sans UAC</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <a href="./README.ja.md">日本語</a> ·
  <a href="./README.ko.md">한국어</a> ·
  <a href="./README.es.md">Español</a> ·
  <a href="./README.de.md">Deutsch</a> ·
  <strong>Français</strong>
</sub>

</div>

---

**Utilitaire léger, sans superflu, code source disponible.** Attendre en file ne doit plus vous couper de vos messages, navigateur ou autre jeu lorsque le client LoL passe au premier plan.

`Utilitaire Léger` · `Faible Empreinte` · `Configuration Simple` · `Résident en Barre Système`

<a id="features"></a>
## Fonctionnalités

<table>
<tr>
<td width="50%" valign="top">

### 🛡️ Restauration de Focus Z-Order
Bloque les vols de focus de `LeagueClientUx.exe` et replace LoL directement derrière sa fenêtre précédente (`Autre Jeu → Bloc-notes → LoL`) — **sans réduire la fenêtre**.

</td>
<td width="50%" valign="top">

### 🎯 Détection d'Intention & Fin de Partie
Les clics manuels sur LoL, barre des tâches ou `Alt+Tab` passent librement. En fin de partie (`EndOfGame` ou fermeture du jeu), Focus Guard se met en pause automatiquement.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### ⚡ Utilitaires LCU Intégrés
**Acceptation Auto** (délai réglable), **ARAM Bench Sniper** avec sélecteur visuel de champions et **Sorts D/F automatiques** par champion via HTTPS local `127.0.0.1`.

</td>
<td width="50%" valign="top">

### 🚀 Lancement Auto avec le Client LoL
Un observateur léger à l'ouverture de session réveille automatiquement LoL Focus Guard au lancement de `LeagueClientUx.exe` (reste dans la zone de notification après fermeture).

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 🎨 8 Thèmes & 8 Langues en Direct
Passez instantanément entre **Sombre (Dark)**, **Gris (Gray)**, **Clair (Light)**, **Verre (Glass)**, **Ombres (Shadow)**, **Hextech**, **Demacia** et **Ionia**, plus **8 langues** sauvegardées dans `%LocalAppData%\LoL-Focus-Guard\settings.json`.

</td>
<td width="50%" valign="top">

### 💬 Expérimental : Chat Rapide & Répétition
Isolé dans l'onglet **Expérimental** (désactivé par défaut). Raccourcis Équipe / Tous plus mode **Répétition (Toggle)** (`≥300ms`) avec indicateur d'état actif.

</td>
</tr>
</table>

<a id="how-it-works"></a>
## Fonctionnement

<div align="center">
  <img src="../architecture.svg" alt="Architecture LoL Focus Guard" width="880" />
</div>

<br />

Surveille les changements de fenêtre via les hooks Windows, rend le focus à votre fenêtre active lorsque `LeagueClientUx.exe` le vole sans action de votre part, et replace LoL derrière son ancre Z-order sans le réduire.

<details>
<summary>Détails techniques : ancrage Z-order, détection d'intention & API LCU</summary>

- **Ancrage Z-Order** : Suit les fenêtres normales au-dessus de `LeagueClientUx.exe` (`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`).
- **Détection d'Intention** : Distingue les vrais clics (`GetAsyncKeyState` + `WindowFromPoint`) et `Alt+Tab` des popups automatiques.
- **API HTTPS LCU Locale** : Se connecte uniquement à `127.0.0.1`.

</details>

<a id="editions"></a>
## Éditions

| Édition | Élévation UAC | Apps Standard | Jeux / Émulateurs Élevés | Idéal Pour |
| :--- | :---: | :---: | :---: | :--- |
| **Mode Admin** *(Recommandé)* | `requireAdministrator` | Compatible | **Compatible** | **Compatible avec les jeux et émulateurs UAC** |
| **Mode Standard** | `asInvoker` (Sans UAC) | Compatible | Bloqué (`Win32 Error 5`) | **Ne supporte pas certains jeux/émulateurs avec UAC** |

> [!TIP]
> **Installateur & Lancement Auto :** Lancez `LoL-Focus-Guard-Setup.exe` pour choisir **Admin** ou **Standard** et créer des raccourcis Bureau / Menu Démarrer. Activez **Lancement auto avec le client LoL** dans l'app.

> [!NOTE]
> **Windows SmartScreen :** Sans certificat de signature commerciale, Windows peut afficher SmartScreen au premier lancement. Cliquez sur **Informations complémentaires → Exécuter quand même**.

<a id="security"></a>
## Sécurité, Vérification & Antivirus

- **Builds CI Transparents :** Chaque binaire est compilé par **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** depuis le code public avec [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), liens **VirusTotal** et **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Fonctions Principales (Riot Vanguard Safe) :** 100% externe — aucune injection DLL, aucune lecture/écriture mémoire, aucune modification de fichiers du jeu.
- **Fonctions Expérimentales (Désactivées par défaut) :** Le Chat Rapide (`RegisterHotKey` + `SendInput`) est isolé dans l'onglet **Expérimental** et ne s'active que lorsque `League of Legends.exe` est au premier plan.

<details>
<summary>Pourquoi VirusTotal peut afficher 1/68 faux positif heuristique (ex. Bkav Pro)</summary>

- Logiciel gratuit sans certificat commercial de signature de code, utilisant l'empaquetage **.NET 8 single-file** et les **APIs standard Win32** (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`). Un moteur antivirus peu courant sur VirusTotal (tel que **Bkav Pro**, `1/68`) peut parfois déclencher un faux positif heuristique, tandis que tous les antivirus majeurs passent sans alerte.
- Vérifiez les empreintes avec `Get-FileHash <fichier> -Algorithm SHA256` ou compilez vous-même avec `.\build.ps1`.

</details>

<a id="license"></a>
## Licence & Usage Commercial

- Sous licence **[PolyForm Noncommercial License 1.0.0](../../LICENSE)** pour un usage personnel, gratuit et éducatif.
- **Usage Commercial Interdit :** Toute vente, revente ou intégration dans un produit commercial sans autorisation écrite est interdite.
- **Partenariats :** Contactez-nous via [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Compiler depuis les Sources

<details>
<summary>Instructions locales (.NET 8 SDK)</summary>

```powershell
# Nécessite Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Fichiers générés dans `dist/` :
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
