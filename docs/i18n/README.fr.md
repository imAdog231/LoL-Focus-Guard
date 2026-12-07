<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Gardez League of Legends discrètement en arrière-plan.**
<br />
Bloquez le vol de focus, préservez l'ordre de vos fenêtres et acceptez les parties localement.

<br />

[Fonctionnalités](#features) · [**Télécharger**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Fonctionnement](#how-it-works) · [Éditions](#editions) · [Sécurité](#security) · [Licence](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**Télécharger l'installeur (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [Portable Admin](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [Portable Standard](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin Mode compatible jeux/émulateurs UAC · Standard Mode sans UAC</sub>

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

**Léger, épuré, code source disponible.** En file d'attente ou en sélection de champions, vous devriez pouvoir répondre à vos messages ou jouer à autre chose sans que le client LoL passe brutalement au premier plan.

`Léger` · `Interface épurée` · `Installation simple` · `Zone de notification`

<a id="features"></a>
## Fonctionnalités

- **Bloque le vol de focus sans minimiser LoL** : Lorsqu'une file ou une transition pousse LoL devant vos fenêtres, il le replace juste derrière la fenêtre précédente (`Autre jeu -> Bloc-notes -> LoL` reste derrière le Bloc-notes) sans vous interrompre.
- **Reconnaît vos clics volontaires** : Cliquer sur LoL, la barre des tâches ou utiliser `Alt+Tab` / `Win` passe librement, avec une sécurité anti-blocage si vous cliquez à nouveau.
- **Autorisation automatique d'après-partie** : À la fin du match (détectée via LCU `EndOfGame` ou fermeture de `League of Legends.exe`), la protection se met en pause selon la durée configurée.
- **Outils LCU intégrés** : Auto-Accept optionnel avec délai réglable, échange prioritaire sur le banc ARAM et règles de sorts D/F par champion (désactivés par défaut).
- **Interface multilingue & Tray** : Changement instantané entre anglais, chinois traditionnel et simplifié sans redémarrage ; réglages enregistrés dans `%LocalAppData%\LoL-Focus-Guard\settings.json`.

<a id="how-it-works"></a>
## Fonctionnement

<div align="center">
  <img src="../architecture.svg" alt="Architecture LoL Focus Guard" width="880" />
</div>

<br />

Surveille les événements de premier plan Windows : lorsque `LeagueClientUx.exe` tente de prendre le focus seul, il rend le focus à votre fenêtre active et replace LoL derrière son ancre Z-Order sans le minimiser.

<details>
<summary>Détails techniques : ancrage Z-Order, détection d'intention et API LCU</summary>

- **Ancrage Z-Order** : Suit les fenêtres normales au-dessus de `LeagueClientUx.exe` via `SetWinEventHook`, `SetWindowPos` et `AttachThreadInput`.
- **Détection d'intention** : Distingue les vrais clics (`GetAsyncKeyState` + `WindowFromPoint`) et `Alt+Tab` des popups automatiques.
- **API HTTPS locale LCU** : Se connecte uniquement à `127.0.0.1` via les arguments du client ou le `lockfile`.

</details>

<a id="editions"></a>
## Éditions

| Édition | Élévation UAC | Apps standard | Jeux / Émulateurs UAC | Idéal pour |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recommandé)* | `requireAdministrator` | Pris en charge | **Pris en charge** | Jeux ou émulateurs lancés en administrateur |
| **Standard Mode** | `asInvoker` (Sans UAC) | Pris en charge | Bloqué (`Win32 Error 5`) | Usage bureautique et apps non élevées |

> [!TIP]
> **Installeur recommandé :** Lancez `LoL-Focus-Guard-Setup.exe` pour choisir **Admin** ou **Standard**, créer un raccourci Bureau et activer le démarrage minimisé dans la zone de notification.

> [!NOTE]
> **Windows SmartScreen :** Ce projet gratuit ne disposant pas de certificat commercial de signature, Windows peut afficher un avertissement au premier lancement. Cliquez sur **Informations complémentaires → Exécuter quand même**.

<a id="security"></a>
## Sécurité, vérification & antivirus

- **Compilations transparentes :** Chaque version est compilée depuis le code public par **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** avec [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), les liens **VirusTotal** dans les **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** et les attestations **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Fonctions principales (Compatible Riot Vanguard) :** Focus Guard et les outils LCU fonctionnent à 100 % en externe — aucune injection DLL, aucune lecture/écriture mémoire et aucune simulation d'entrée en jeu.
- **Chat rapide (Expérimental, désactivé par défaut) :** N'enregistre les raccourcis (`RegisterHotKey`) qu'à l'activation manuelle et n'utilise `SendInput` que lorsque `League of Legends.exe` est au premier plan.

<details>
<summary>Pourquoi de faux positifs heuristiques peuvent apparaître et comment vérifier</summary>

- Ce logiciel gratuit sans certificat commercial utilise des API Windows standard (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`), ce qui peut parfois déclencher des alertes heuristiques.
- Vérifiez les empreintes via `Get-FileHash <fichier> -Algorithm SHA256`, consultez les rapports VirusTotal sur **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** ou compilez vous-même avec `.\build.ps1`.

</details>

<a id="license"></a>
## Licence & usage commercial

- Distribué sous licence **[PolyForm Noncommercial 1.0.0](../../LICENSE)** pour un usage personnel, gratuit et éducatif.
- **Usage commercial interdit :** Sans autorisation écrite explicite de l'auteur, toute utilisation commerciale — vente, revente, offre groupée payante, intégration dans un produit payant ou activité lucrative — est strictement interdite.
- **Partenariats commerciaux :** Pour une licence commerciale ou une intégration sur mesure, contactez-nous via [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Compiler depuis les sources

<details>
<summary>Instructions de compilation locale (.NET 8 SDK)</summary>

```powershell
# Nécessite Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Fichiers générés dans `dist/` :
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
