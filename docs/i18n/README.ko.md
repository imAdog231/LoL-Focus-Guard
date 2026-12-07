<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**리그 오브 레전드 클라이언트를 조용히 백그라운드에 유지하세요.**
<br />
포커스 강탈을 차단하고 창 순서를 그대로 유지하며 매칭 자동 수락까지 로컬에서 처리합니다.

<br />

[주요 기능](#features) · [**다운로드**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [동작 원리](#how-it-works) · [에디션 비교](#editions) · [보안 및 검증](#security) · [라이선스](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**설치 파일 다운로드 (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [무설치 Admin 버전](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [무설치 Standard 버전](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin 버전은 UAC 관리자 게임·앱플레이어 지원 · Standard 버전은 UAC 없음</sub>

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

**가볍고 깔끔한 소스 공개 유틸리티.** 큐를 기다리거나 챔피언을 고르는 동안 다른 게임이나 메신저를 쓰다가 갑자기 롤 클라이언트가 화면을 덮어버리는 불편함을 없애줍니다.

`가벼운 점유율` · `깔끔한 UI` · `원클릭 설치` · `트레이 상주`

<a id="features"></a>
## 주요 기능

- **창을 최소화하지 않고 포커스 강탈 차단**：큐 수락 창이나 화면 전환 시 롤이 앞으로 튀어나오면 최소화하지 않고 원래 있던 창 레이어(예: 다른 게임 → 메모장 → 롤이면 메모장 뒤)로 바로 되돌립니다.
- **사용자의 직접 클릭은 정확히 구분**：롤 창 클릭, 작업 표시줄 클릭, `Alt+Tab` 전환은 정상 통과하며 실수로 잠기지 않도록 클릭 잠금 해제 안전장치를 제공합니다.
- **게임 종료 후 결과 화면 자동 허용**：게임이 끝나면(LCU `EndOfGame` 단계 또는 `League of Legends.exe` 종료 감지) 설정한 시간 동안 자동으로 차단을 해제해 결과 창이 정상 표시됩니다.
- **내장 LCU 편의 기능**：매칭 자동 수락(지연 시간 설정), 칼바람 나락(ARAM) 벤치 우선순위 자동 스왑, 챔피언별 D/F 소환사 주문 자동 변경을 지원합니다(고급 기능은 기본 꺼짐).
- **다국어 UI 및 트레이 모드**：재시작 없이 영어·번체·간체 전환을 지원하며, 창을 닫으면 시스템 트레이로 최소화되고 설정은 `%LocalAppData%\LoL-Focus-Guard\settings.json`에 저장됩니다.

<a id="how-it-works"></a>
## 동작 원리

<div align="center">
  <img src="../architecture.svg" alt="LoL Focus Guard 아키텍처 다이어그램" width="880" />
</div>

<br />

Windows 포그라운드 이벤트 훅을 감시해 `LeagueClientUx.exe`가 임의로 포커스를 가져갈 때 직전 활성 창으로 포커스를 되돌리고 롤 창을 원래 Z-Order 위치로 복원합니다.

<details>
<summary>기술 세부 정보：Z-Order 복원, 입력 판별 및 LCU API</summary>

- **Z-Order 앵커**：롤 창 위에 있는 일반 창 목록을 추적해 `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`으로 정확한 계층을 복원합니다.
- **입력 판별**：`GetAsyncKeyState` + `WindowFromPoint`로 실제 사용자 클릭과 클라이언트 자동 팝업을 구분합니다.
- **로컬 LCU HTTPS API**：`127.0.0.1` 로컬 주소로만 통신하여 매칭 수락과 게임 종료 상태를 확인합니다.

</details>

<a id="editions"></a>
## 에디션 비교

| 에디션 | UAC 권한 | 일반 앱 | 관리자 권한 게임 / 앱플레이어 | 권장 대상 |
| :--- | :---: | :---: | :---: | :--- |
| **Admin 버전** *(권장)* | `requireAdministrator` | 지원 | **완벽 지원** | UAC 관리자 권한 게임 또는 앱플레이어 사용 시 |
| **Standard 버전** | `asInvoker` (UAC 없음) | 지원 | 차단됨 (`Win32 Error 5`) | 일반 데스크톱 프로그램만 사용 시 |

> [!TIP]
> **설치 파일 권장：** `LoL-Focus-Guard-Setup.exe`를 실행하면 마법사에서 **Admin** / **Standard** 선택, 바탕 화면 바로 가기, Windows 시작 시 트레이 최소화 실행을 간편하게 설정할 수 있습니다.

> [!NOTE]
> **Windows SmartScreen 안내：** 상용 코드 서명 인증서가 없는 무료 소스 공개 소프트웨어이므로 첫 실행 시 경고가 뜰 수 있습니다. **추가 정보 → 실행**을 누르면 정상 실행됩니다.

<a id="security"></a>
## 보안, 검증 및 백신 안내

- **투명한 CI 빌드 및 무결성 검증：** 모든 릴리스는 **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** 에서 공개 소스로 직접 빌드되며 [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 의 **VirusTotal** 링크, **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)** 증명이 함께 제공됩니다.
- **핵심 기능（Riot Vanguard 호환）：** 포커스 보호 및 LCU 유틸리티는 100% 외부 API 방식으로 동작하며 DLL 인젝션, 게임 메모리 읽기/쓰기, 게임 내 입력 시뮬레이션을 전혀 하지 않습니다.
- **빠른 채팅（실험적 옵션·기본 꺼짐）：** 수동으로 켠 경우에만 Windows `RegisterHotKey`로 단축키를 등록하며, `League of Legends.exe`가 포그라운드일 때만 표준 `SendInput` 스캔코드로 채팅 입력을 전송합니다.

<details>
<summary>백신 오탐 가능성 및 로컬 검증 방법</summary>

- 유료 코드 서명이 없는 무료 소프트웨어이며, 클릭 감지와 창 순서 제어를 위해 표준 Win32 API(`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`)를 사용하므로 일부 백신에서 휴리스틱 오탐이 발생할 수 있습니다.
- PowerShell에서 `Get-FileHash <파일> -Algorithm SHA256`으로 해시를 대조하거나 **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** 의 VirusTotal 결과를 확인하고, 원하면 `.\build.ps1`로 직접 빌드할 수 있습니다.

</details>

<a id="license"></a>
## 라이선스 및 상업적 이용

- 본 프로젝트는 개인의 무료 사용 및 학습 목적을 위해 **[PolyForm Noncommercial 1.0.0](../../LICENSE)** 라이선스로 배포됩니다.
- **무단 상업적 이용 금지：** 저작자의 명시적 서면 허가 없이 판매, 재판매, 유료 번들링, 상용 제품 내장 등 어떠한 형태의 영리적·상업적 이용도 금지됩니다.
- **상업적 제휴 및 라이선스 문의：** 상업적 라이선스나 맞춤형 통합에 관심이 있다면 [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues)를 통해 연락해 주세요.

<a id="build"></a>
## 소스에서 빌드하기

<details>
<summary>개발자 빌드 명령어 펼치기 (.NET 8 SDK)</summary>

```powershell
# Windows x64 + .NET 8.0 SDK 필요
.\build.ps1
```

빌드 결과물(`dist/`):
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
