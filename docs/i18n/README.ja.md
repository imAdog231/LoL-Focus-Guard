<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**League of Legends を静かにバックグラウンドへ。**
<br />
フォーカス奪取を防ぎ、ウィンドウの重なり順を保ったまま自動承認もローカルで完結。

<br />

[機能紹介](#features) · [**ダウンロード**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [仕組み](#how-it-works) · [エディション](#editions) · [セキュリティ](#security) · [ライセンス](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**インストーラー (.exe) をダウンロード**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [ポータブル Admin 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [ポータブル Standard 版](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin 版は UAC 権限ゲーム・エミュレータ対応 · Standard 版は UAC 不要</sub>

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

**軽量・シンプル・ソース公開。** マッチング待ちやチャンピオン選択中にチャットや別ゲームをしていても、LoL クライアントが勝手に最前面へ割り込むのを防ぎます。

`軽量設計` · `シンプルな UI` · `簡単セットアップ` · `トレイ常駐`

<a id="features"></a>
## 機能紹介

- **最小化せずにフォーカス奪取をブロック**：キューのポップアップや画面遷移で LoL が前に出てきても、元のウィンドウ階層（例：別ゲーム → メモ帳 → LoL ならメモ帳の後ろ）へそのまま戻すため、作業や他ゲームを中断しません。
- **手動操作はしっかり許可**：LoL ウィンドウやタスクバーのクリック、`Alt+Tab` / `Win` での切り替えはそのまま通過します。誤ロック防止の解除機構も備えています。
- **試合終了後のリザルト画面は自動許可**：試合終了（LCU の `EndOfGame` や `League of Legends.exe` の終了）を検知すると一時的にガードを緩め、リザルト画面を自然に表示します（秒数は UI から調整可能）。
- **便利な LCU 連携機能**：マッチ自動承認（遅延設定可）、ARAM ベンチ自動スワップ、チャンピオン別の D/F サモナースペル自動設定を内蔵（高度な機能は初期状態でオフ）。
- **多言語 UI ＆ システムトレイ常駐**：英語・繁体字・簡体字をアプリ再起動なしで切り替え可能。設定は `%LocalAppData%\LoL-Focus-Guard\settings.json` に自動保存されます。

<a id="how-it-works"></a>
## 仕組み

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard アーキテクチャ図" width="880" />
</div>

<br />

Windows のフォアグラウンドイベントフックを監視し、`LeagueClientUx.exe` が自動でフォーカスを奪った際に元のアクティブウィンドウへフォーカスを返して、LoL を最小化せず元の Z オーダー位置へ戻します。

<details>
<summary>技術詳細：Z オーダー保持・操作判定・LCU API</summary>

- **Z オーダーアンカー**：LoL より手前にある通常ウィンドウを常時把握し、`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput` で元の層へ戻します。
- **操作判定**：`GetAsyncKeyState` + `WindowFromPoint` により、ユーザー自身のクリックや `Alt+Tab` とクライアントの自動割り込みを区別します。
- **ローカル LCU HTTPS API**：`127.0.0.1` のみに接続し、レディチェック承認や試合後フェーズ検知を行います。

</details>

<a id="editions"></a>
## エディション選択

| エディション | UAC 権限 | 通常アプリ | 管理者権限ゲーム／エミュレータ | おすすめ用途 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 版** *(推奨)* | `requireAdministrator` | 対応 | **完全対応** | UAC 管理者権限のゲームやエミュレータと併用 |
| **Standard 版** | `asInvoker`（UAC なし） | 対応 | 非対応（`Win32 Error 5`） | 一般的なデスクトップアプリのみ使用時 |

> [!TIP]
> **インストーラー推奨：** `LoL-Focus-Guard-Setup.exe` を使うと、セットアップ画面で **Admin** / **Standard** の選択、デスクトップショートカット作成、Windows 起動時のトレイ最小化起動をまとめて設定できます。

> [!NOTE]
> **Windows SmartScreen について：** 本ソフトは商用コード署名証明書を持たない無料のソース公開ソフトウェアです。初回起動時に警告が表示された場合は「詳細情報 → 実行」をクリックしてください。

<a id="security"></a>
## セキュリティ・検証・ウイルス対策

- **透明な CI ビルドと検証：** すべてのリリースは **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** で公開ソースから自動ビルドされ、[`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt)、**[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 内の **VirusTotal** リンク、**[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 証明書が付与されます。
- **コア機能（Riot Vanguard 完全互換）：** フォーカス保護と LCU 連携は 100% 外部 API のみで動作し、DLL インジェクション・ゲームメモリ読み書き・ゲーム内入力シミュレーションは一切行いません。
- **クイックチャット（実験的オプション・初期状態オフ）：** 手動で有効化したときのみ `RegisterHotKey` を登録し、`League of Legends.exe` が前面にある場合のみ標準の `SendInput` スキャンコードでチャット入力を行います。

<details>
<summary>ヒューリスティック誤検知の可能性とローカル検証方法</summary>

- 商用署名のない無料ソフトウェアであり、クリック判定やウィンドウ制御に標準 Win32 API（`SetWinEventHook`、`GetAsyncKeyState`、`SetWindowPos`）を使用しているため、一部のウイルス対策ソフトで誤検知される場合があります。
- `Get-FileHash <ファイル> -Algorithm SHA256` でのハッシュ確認、**[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** の VirusTotal 結果の確認、または `.\build.ps1` での自己ビルドが可能です。

</details>

<a id="license"></a>
## ライセンスと商用利用

- 本プロジェクトは **[PolyForm Noncommercial 1.0.0](../../LICENSE)** の下で公開されており、個人での無料利用および学習目的にのみ使用できます。
- **無断での商用利用禁止：** 作者の明示的な書面許可なく、販売・再販・有料バンドル・商用製品への組み込み、その他あらゆる営利目的での利用を固く禁じます。
- **商用ライセンス・提携について：** 商用利用やカスタム統合をご希望の場合は、[GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) よりお問い合わせください。

<a id="build"></a>
## ソースからのビルド

<details>
<summary>開発者向けビルド手順（.NET 8 SDK）</summary>

```powershell
# Windows x64 + .NET 8.0 SDK が必要です
.\build.ps1
```

出力先（`dist/`）：
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
