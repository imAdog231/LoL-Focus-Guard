<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**League of Legends を静かにバックグラウンドへ。**
<br />
フォーカス奪取をブロックし、ウィンドウの重なり順を保ったままマッチングも自動承認。

<br />

[機能紹介](#features) · [**ダウンロード**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [仕組み](#how-it-works) · [エディション](#editions) · [安全性](#security) · [ライセンス](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-ja.svg" alt="最新インストーラー (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">ポータブル Admin 版</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">ポータブル Standard 版</a>
</sub>
<br />
<sub>Admin 版は UAC ゲーム・エミュレータ対応 · Standard 版は UAC 不要</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <strong>日本語</strong> ·
  <a href="./README.ko.md">한국어</a> ·
  <a href="./README.es.md">Español</a> ·
  <a href="./README.de.md">Deutsch</a> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**軽量、クリーン、ソース公開。** キュー待ち中にチャットやブラウザ、別ゲームを触っていても、LoL クライアントの勝手な割り込みに邪魔されません。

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
## 機能紹介

- **非侵入型 Z-Order フォーカス保護**：キューポップやピック移行時に LoL が最前面へ割り込んでも、最小化せず直前のウィンドウの背後（例：他ゲーム → メモ帳 → LoL ならメモ帳の後ろ）へ戻します。手動クリックや `Alt+Tab` 切り替えは誤ブロック防止付きで通過し、試合終了後はリザルト画面用に自動一時停止します（デフォルト `8` 秒、変更可）。
- **LCU 自動承認＆ピック補助**：ローカル `127.0.0.1` HTTPS 通信のみで動作し、マッチング自動承認（遅延調整可）、ビジュアルピッカー付き ARAM ベンチ自動スワップ、チャンピオン別 D / F サモナースペル自動設定（全モード／ARAM／サモナーズリフト対応）を提供します。
- **8 種のテーマ＆8 言語ライブ切替**：4 種のシンプルテーマ（黒、灰、白、ガラス）と 4 種の LoL ユニバーステーマ（シャドウ、ヘクステック、デマーシア、アイオニア）に加え、日本語・英語・繁簡中国語・韓国語・スペイン語・ドイツ語・フランス語を即時切り替えできます。
- **柔軟な起動オプション、安全な更新＆匿名化診断**：Windows 起動時自動起動、LoL クライアント連動起動（`--watch-lol`）、システムトレイ常駐に対応。SHA-256 検証付き自動アップデート、What's New ダイアログ、個人情報を自動マスクする不具合報告・診断ダイアログを備えています。
- **クイックチャット（実験的機能、デフォルト OFF）**：実験的機能セクションに分離されており、`League of Legends.exe` が最前面の時のみ `RegisterHotKey` とハードウェアスキャンコード `SendInput` で定型文を送信します。単発送信とカスタム間隔（`≥300ms`）の連投トグルに対応しています。

<details>
<summary>テーマ一覧・起動モード・設定の保存先</summary>

- **9 種の内蔵テーマ**：`黒 (Dark)`、`灰 (Gray)`、`白 (Light)`、`ガラス (Glass)`、`シャドウ (Shadow)`、`ヘクステック (Hextech)`、`ノクサス (Noxus)`、`極地 (Freljord)`、`アイオニア (Ionia)`。
- **起動モード**：システム設定から **Windows 起動時に自動起動**（`--minimized`）または **LoL クライアント起動時に自動起動**（`--watch-lol`）を選択できます。
- **設定保存先**：`%LocalAppData%\LoL-Focus-Guard\settings.json`

</details>

<a id="how-it-works"></a>
## 仕組み

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard アーキテクチャ" width="880" />
</div>

<br />

Windows イベントフックでフォアグラウンド変更を監視し、`LeagueClientUx.exe` が無断でフォーカスを奪った際に元のウィンドウへフォーカスを戻し、LoL を最小化せず直前のウィンドウ背後へ再配置します。

<details>
<summary>技術詳細：Z-Order アンカー、意図判定、LCU API</summary>

- **Z-Order アンカー**: `LeagueClientUx.exe` より前面にある通常ウィンドウを記録し、`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` で元の位置へ戻します。
- **操作意図判定**: `GetAsyncKeyState` + `WindowFromPoint` や `Alt+Tab` を検知し、手動操作と自動ポップアップを区別します。
- **ローカル LCU HTTPS API**: `127.0.0.1` にのみ接続し、自動承認・試合終了検知・ピック補助を行います。

</details>

<a id="editions"></a>
## エディション選択

| エディション | UAC 権限 | 通常アプリ | 昇格ゲーム / エミュレータ | 推奨対象 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推奨)* | `requireAdministrator` | 対応 | **完全対応** | **UAC 権限ゲーム・エミュレータに対応** |
| **Standard 版** | `asInvoker`（UAC なし） | 対応 | 非対応（`Win32 Error 5`） | **一部の高権限（UAC）ゲーム／エミュレータ非対応** |

> [!TIP]
> **インストーラーと自動起動：** `LoL-Focus-Guard-Setup.exe` から **Admin** / **Standard** を選択し、デスクトップ・スタートメニューショートカットや Windows 自動起動を設定できます。アプリ内の「システム設定」からも変更可能です。

> [!NOTE]
> **Windows SmartScreen：** 商用コード署名証明書を使用していないため初回起動時に警告が出ることがあります。**「詳細情報 → 実行」** で起動できます。

<a id="security"></a>
## セキュリティ・検証・ウイルス対策

- **透明な CI ビルドとハッシュ：** すべてのバイナリは **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** で公開ソースから直接ビルドされ、[`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** の **VirusTotal** リンク、**[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** が付属します。
- **コア機能（Riot Vanguard 対応）：** 100% 外部動作——DLL インジェクション、メモリ読み書き、ファイル改変、ゲーム内入力エミュレーションは一切行いません。
- **実験的機能（デフォルト OFF）：** クイックチャット（`RegisterHotKey` + `SendInput`）は「実験的機能」セクションに隔離されており、手動で有効化した場合のみ `League of Legends.exe` 前面時に動作します。

<details>
<summary>VirusTotal での 1/68 ヒューリスティック誤検知（Bkav Pro 等）と検証方法</summary>

- 商用コード署名証明書を持たず、**.NET 8 単一ファイルパッケージ** と標準 **Win32 ウィンドウ API**（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`）を使用しているため、VirusTotal 上で一部のマイナーなエンジン（例：**Bkav Pro**, `1/68`）がヒューリスティック誤検知を出すことがありますが、主要 Tier-1 セキュリティソフトはすべて正常に通過します。
- PowerShell で `Get-FileHash <ファイル> -Algorithm SHA256` を実行してハッシュを確認するか、`.\build.ps1` でソースから直接ビルドできます。

</details>

<a id="license"></a>
## ライセンスと商用利用

- **[PolyForm Noncommercial 1.0.0](../../LICENSE)** に基づき、個人・非営利・教育目的でのみ無料利用できます。
- **商用利用禁止：** 作者の書面による許可なく、販売・再配布・有料バンドル・商用製品への組み込みは禁止されています。
- **商用ライセンス：** 商用利用やカスタム統合については [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) よりお問い合わせください。

<a id="build"></a>
## ソースからのビルド

<details>
<summary>ローカルビルド手順（.NET 8 SDK）</summary>

```powershell
# Windows x64 + .NET 8.0 SDK が必要です
.\build.ps1
```

出力先 `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
