<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Mantén League of Legends en segundo plano.**
<br />
Bloquea robos de enfoque, conserva el orden de tus ventanas y automatiza la cola — localmente.

<br />

[Características](#features) · [**Descargar**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Cómo Funciona](#how-it-works) · [Ediciones](#editions) · [Seguridad](#security) · [Licencia](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![.NET 8 WPF](https://img.shields.io/badge/.NET%208-WPF-512BD4?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

<a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe">
  <img src="../../assets/btn-download-es.svg" alt="Descargar Instalador (.exe)" width="310" />
</a>
<br />
<sub>
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe">Portable Admin</a> ·
  <a href="https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe">Portable Estándar</a>
</sub>
<br />
<sub>Modo Admin compatible con juegos/emuladores UAC · Modo Estándar sin UAC</sub>

<br /><br />

<sub>
  <a href="../../README.md">English</a> ·
  <a href="./README.zh-TW.md">繁體中文</a> ·
  <a href="./README.zh-CN.md">简体中文</a> ·
  <a href="./README.ja.md">日本語</a> ·
  <a href="./README.ko.md">한국어</a> ·
  <strong>Español</strong> ·
  <a href="./README.de.md">Deutsch</a> ·
  <a href="./README.fr.md">Français</a>
</sub>

</div>

---

**Utilidad ligera, sin bloat, código disponible.** Esperar en cola no debería interrumpir tus mensajes, navegador u otro juego cada vez que el cliente de LoL salta al frente.

`Utilidad Ligera` · `Bajo Consumo` · `Configuración Simple` · `Residente en Bandeja`

<a id="features"></a>
## Características

<table>
<tr>
<td width="50%" valign="top">

### 🛡️ Restauración de Enfoque Z-Order
Bloquea a `LeagueClientUx.exe` cuando roba el primer plano y lo devuelve detrás de su capa de ventana anterior (`Otro Juego → Bloc de Notas → LoL`) — **sin minimizar**.

</td>
<td width="50%" valign="top">

### 🎯 Detección de Intención y Post-Partida
Los clics manuales en LoL, barra de tareas o `Alt+Tab` pasan sin bloqueos. Al terminar la partida (`EndOfGame` o cierre del juego), se pausa automáticamente para mostrar las estadísticas.

</td>
</tr>
<tr>
<td width="50%" valign="top">

### ⚡ Utilidades LCU Integradas
**Auto-Aceptar** partidas (retraso ajustable), **ARAM Bench Sniper** con selector visual de campeones y **Hechizos D/F automáticos** por campeón vía HTTPS local `127.0.0.1`.

</td>
<td width="50%" valign="top">

### 🚀 Inicio Automático con LoL
Ejecuta un monitor ligero al iniciar sesión que despierta LoL Focus Guard automáticamente cuando se abre `LeagueClientUx.exe` (permanece en bandeja al cerrar LoL).

</td>
</tr>
<tr>
<td width="50%" valign="top">

### 🎨 8 Temas y 8 Idiomas en Vivo
Cambia al instante entre **Oscuro (Dark)**, **Gris (Gray)**, **Claro (Light)**, **Cristal (Glass)**, **Sombras (Shadow)**, **Hextech**, **Demacia** y **Jonia (Ionia)**, además de **8 idiomas** guardados en `%LocalAppData%\LoL-Focus-Guard\settings.json`.

</td>
<td width="50%" valign="top">

### 💬 Experimental: Chat Rápido y Repetición
Aislado en la pestaña **Experimental** (desactivado por defecto). Atajos para chat de Equipo / Todos más modo **Repetición (Toggle)** con intervalo configurable (`≥300ms`).

</td>
</tr>
</table>

<a id="how-it-works"></a>
## Cómo Funciona

<div align="center">
  <img src="../architecture.svg" alt="Arquitectura de LoL Focus Guard" width="880" />
</div>

<br />

Observa cambios de ventana mediante hooks de Windows, devuelve el enfoque a tu ventana activa cuando `LeagueClientUx.exe` lo roba sin permiso y lo reubica detrás de su ancla Z-order anterior sin minimizar.

<details>
<summary>Detalles técnicos: anclaje Z-order, intención e integración LCU</summary>

- **Anclaje Z-Order**: Rastrea ventanas normales sobre `LeagueClientUx.exe` (`SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`).
- **Detección de Intención**: Distingue clics reales (`GetAsyncKeyState` + `WindowFromPoint`) y `Alt+Tab` de ventanas emergentes automáticas.
- **LCU HTTPS API Local**: Conecta solo a `127.0.0.1` para auto-aceptar, detectar fin de partida y asistir en selección.

</details>

<a id="editions"></a>
## Ediciones

| Edición | Elevación UAC | Apps Estándar | Juegos / Emuladores Elevados | Ideal Para |
| :--- | :---: | :---: | :---: | :--- |
| **Modo Admin** *(Recomendado)* | `requireAdministrator` | Compatible | **Compatible** | **Compatible con juegos y emuladores con UAC** |
| **Modo Estándar** | `asInvoker` (Sin UAC) | Compatible | Bloqueado (`Win32 Error 5`) | **No compatible con algunos juegos/emuladores con UAC** |

> [!TIP]
> **Instalador e Inicio con LoL:** Ejecuta `LoL-Focus-Guard-Setup.exe` para elegir **Admin** o **Estándar** y crear accesos directos en Escritorio o Menú Inicio. Activa **Iniciar automáticamente con LoL** dentro de la app.

> [!NOTE]
> **Windows SmartScreen:** Al no usar un certificado comercial de firma de código, Windows puede mostrar SmartScreen la primera vez. Haz clic en **Más información → Ejecutar de todas formas**.

<a id="security"></a>
## Seguridad, Verificación y Antivirus

- **Compilaciones CI Transparentes:** Cada binario se compila en **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** desde código público e incluye [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), enlaces a **VirusTotal** y **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Funciones Principales (Riot Vanguard Safe):** 100% externo — cero inyección DLL, cero lectura/escritura de memoria, cero modificación de archivos del juego.
- **Funciones Experimentales (Desactivadas por defecto):** El Chat Rápido (`RegisterHotKey` + `SendInput`) está aislado en la pestaña **Experimental** y solo actúa con `League of Legends.exe` en primer plano.

<details>
<summary>Por qué VirusTotal puede mostrar 1/68 falso positivo heurístico (ej. Bkav Pro)</summary>

- Es software gratuito sin certificado comercial de firma de código y usa empaquetado **.NET 8 single-file** más **APIs estándar de ventanas Win32** (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`). Por ello, algún motor poco común en VirusTotal (como **Bkav Pro**, `1/68`) puede marcar un falso positivo heurístico mientras los antivirus principales pasan limpios.
- Puedes verificar los hashes con `Get-FileHash <archivo> -Algorithm SHA256` o compilar tú mismo con `.\build.ps1`.

</details>

<a id="license"></a>
## Licencia y Uso Comercial

- Bajo licencia **[PolyForm Noncommercial License 1.0.0](../../LICENSE)** para uso personal, gratuito y educativo.
- **Uso Comercial Prohibido:** Prohibida la venta, reventa o integración en productos comerciales sin permiso escrito.
- **Alianzas Comerciales:** Contacta mediante [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Compilar desde Código Fuente

<details>
<summary>Instrucciones locales (.NET 8 SDK)</summary>

```powershell
# Requiere Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Archivos generados en `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
