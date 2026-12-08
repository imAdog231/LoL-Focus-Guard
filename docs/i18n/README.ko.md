<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**리그 오브 레전드를 백그라운드에 조용히 두세요.**
<br />
포커스 탈취를 차단하고 창 계층 순서를 유지하며 매치 자동 수락까지 로컬에서 처리합니다.

<br />

[기능 소개](#features) · [**다운로드**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [작동 원리](#how-it-works) · [에디션](#editions) · [보안](#security) · [라이선스](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-ko.svg" alt="최신 설치 파일 다운로드 (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">포터블 Admin 버전</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">포터블 Standard 버전</a>
</sub>
<br />
<sub>Admin 버전: UAC 게임/에뮬레이터 지원 · Standard 버전: UAC 없음</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <a href="./README.ja.md">日本語</a> ·
  <strong>한국어</strong> ·
  <a href="./README.es.md">Español</a> ·
  <a href="./README.de.md">Deutsch</a> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**가볍고 깔끔하며 소스 공개.** 큐를 기다리는 동안 채팅, 웹 서핑, 다른 게임을 하다가 LoL 클라이언트가 갑자기 앞으로 튀어나와 방해받는 일이 없어집니다.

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
## 기능 소개

- **비침투형 Z-Order 포커스 보호**: 매치 잡힘이나 픽 전환 시 `LeagueClientUx.exe`가 포커스를 빼앗아도 최소화하지 않고 직전 창 계층 뒤(`다른 게임 -> 메모장 -> LoL`)로 즉시 돌려보냅니다. 직접 클릭과 `Alt+Tab` 전환은 잠금 방지 보호와 함께 통과하며, 경기 종료 후 결과 화면을 위해 자동으로 일시 중지됩니다(기본 `8`초, 조절 가능).
- **LCU 자동 수락 및 픽 보조**: 로컬 `127.0.0.1` HTTPS 통신만 사용하여 매치 자동 수락(지연 조절), 시각적 챔피언 선택기가 포함된 칼바람 나락 벤치 우선순위 스나이퍼, 챔피언별 D / F 소환사 주문 자동 설정(모든 모드 / 칼바람 / 협곡)을 지원합니다.
- **8가지 테마 및 8개 언어 실시간 전환**: 4가지 미니멀 테마(다크, 그레이, 라이트, 글래스)와 4가지 롤 유니버스 테마(그림자 군도, 마법공학, 데마시아, 아이오니아)를 제공하며 8개 언어 UI를 재시작 없이 전환할 수 있습니다.
- **유연한 시작 옵션, 안전한 업데이트 및 마스킹된 진단**: Windows 시작 시 자동 실행, LoL 클라이언트 실행 시 자동 깨우기(`--watch-lol`), 시스템 트레이 상주를 지원합니다. SHA-256 검증 자동 업데이트, What's New 안내, 개인정보가 자동 마스킹되는 피드백 및 진단 보고서를 제공합니다.
- **빠른 채팅 (실험실 기능, 기본 꺼짐)**: 실험실 섹션에 격리되어 있으며 `League of Legends.exe`가 활성 창일 때만 `RegisterHotKey` 및 하드웨어 스캔코드 `SendInput`으로 정형문을 전송합니다. 단일 전송 및 사용자 지정 간격(`≥300ms`) 반복 토글을 지원합니다.

<details>
<summary>테마 프리셋, 시작 모드 및 설정 저장 위치</summary>

- **9가지 내장 테마**: `다크 (Dark)`, `그레이 (Gray)`, `라이트 (Light)`, `글래스 (Glass)`, `그림자 군도 (Shadow)`, `마법공학 (Hextech)`, `녹서스 (Noxus)`, `극지 (Freljord)`, `아이오니아 (Ionia)`.
- **시작 모드**: 시스템 설정에서 **Windows 시작 시 자동 실행**(`--minimized`) 또는 **LoL 클라이언트 실행 시 자동 시작**(`--watch-lol`)을 선택할 수 있습니다.
- **설정 저장**: `%LocalAppData%\LoL-Focus-Guard\settings.json`

</details>

<a id="how-it-works"></a>
## 작동 원리

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard 아키텍처" width="880" />
</div>

<br />

Windows 이벤트 훅으로 포그라운드 창 전환을 감시하고, `LeagueClientUx.exe`가 무단으로 포커스를 훔칠 때 활성 창으로 포커스를 되돌리며 LoL을 최소화 없이 이전 창 뒤로 배치합니다.

<details>
<summary>기술 세부 정보: Z-Order 앵커, 의도 감지, LCU API</summary>

- **Z-Order 앵커**: `LeagueClientUx.exe` 위의 일반 창 계층을 추적하여 `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`으로 복원합니다.
- **의도 감지**: `GetAsyncKeyState` + `WindowFromPoint`와 `Alt+Tab` 전환을 구분하여 사용자 조작과 팝업을 판별합니다.
- **로컬 LCU HTTPS API**: `127.0.0.1`에만 연결하여 자동 수락, 경기 종료 감지, 픽 보조를 처리합니다.

</details>

<a id="editions"></a>
## 에디션 선택

| 에디션 | UAC 권한 | 일반 앱 | 승격된 게임 / 에뮬레이터 | 권장 대상 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 버전** *(권장)* | `requireAdministrator` | 지원 | **완벽 지원** | **UAC 권한 게임 및 에뮬레이터 호환** |
| **Standard 버전** | `asInvoker` (UAC 없음) | 지원 | 차단됨 (`Win32 Error 5`) | **일부 고권한(UAC) 게임/에뮬레이터 미지원** |

> [!TIP]
> **설치 및 자동 실행:** `LoL-Focus-Guard-Setup.exe`에서 **Admin** 또는 **Standard**를 선택하고 바탕화면/시작 메뉴 바로가기 또는 Windows 자동 시작을 설정할 수 있습니다. 앱 내 시스템 설정에서도 변경 가능합니다.

> [!NOTE]
> **Windows SmartScreen:** 상용 코드 서명 인증서가 없어 첫 실행 시 경고가 표시될 수 있습니다. **추가 정보 → 실행**을 클릭하세요.

<a id="security"></a>
## 보안, 검증 및 백신 오탐 안내

- **투명한 CI 빌드 및 해시:** 모든 바이너리는 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 에서 공개 소스로 직접 빌드되며 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 내 **VirusTotal** 링크, **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 를 제공합니다.
- **핵심 기능 (Riot Vanguard 안전):** 100% 외부 동작 — DLL 인젝션, 메모리 읽기/쓰기, 파일 변조, 게임 내 입력 시뮬레이션이 전혀 없습니다.
- **실험실 기능 (기본 꺼짐):** 빠른 채팅(`RegisterHotKey` + `SendInput`)은 실험실 섹션에 격리되어 있으며 기본 비활성화 상태입니다.

<details>
<summary>VirusTotal 1/68 휴리스틱 오탐(Bkav Pro 등) 발생 이유 및 검증 방법</summary>

- 상용 코드 서명 인증서가 없는 무료 공개 소프트웨어이며, **.NET 8 단일 파일 패키징**과 표준 **Win32 창 API**(`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`)를 사용하므로 VirusTotal에서 일부 마이너 백신(예: **Bkav Pro**, `1/68`)이 휴리스틱 오탐을 낼 수 있습니다. 주요 Tier-1 백신은 모두 정상 통과합니다.
- PowerShell에서 `Get-FileHash <파일> -Algorithm SHA256`으로 해시를 확인하거나 `.\build.ps1`로 직접 빌드할 수 있습니다.

</details>

<a id="license"></a>
## 라이선스 및 상업적 이용

- **[PolyForm Noncommercial 1.0.0](../../LICENSE)** 에 따라 개인, 무료 및 교육 목적으로만 사용할 수 있습니다.
- **상업적 이용 금지:** 저자의 명시적 서면 허가 없이 판매, 재배포, 유료 번들링, 상용 제품 탑재는 엄격히 금지됩니다.
- **상업적 제휴:** [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues) 로 문의하세요.

<a id="build"></a>
## 소스에서 빌드

<details>
<summary>로컬 빌드 방법 (.NET 8 SDK)</summary>

```powershell
# Windows x64 + .NET 8.0 SDK 필요
.\build.ps1
```

출력 위치 `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
