<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="../../assets/logo-wordmark-dark.svg" />
  <source media="(prefers-color-scheme: light)" srcset="../../assets/logo-wordmark-light.svg" />
  <img src="../../assets/logo-wordmark-dark.svg" alt="LoL Focus Guard" width="360" />
</picture>

<br />

**Mantén League of Legends en segundo plano.**
<br />
Evita el robo de foco, conserva el orden de tus ventanas y acepta partidas automáticamente de forma local.

<br />

[Funciones](#features) · [**Descargar**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest) · [Cómo funciona](#how-it-works) · [Ediciones](#editions) · [Seguridad](#security) · [Licencia](#license)

<br />

[![Download](https://img.shields.io/github/v/release/imAdog231/LoL-Focus-Guard?style=flat-square&label=Download&labelColor=1E293B&color=0D9488)](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)
![Windows](https://img.shields.io/badge/Windows-10%20%2F%2011-334155?style=flat-square&labelColor=1E293B)
![Vanguard Safe](https://img.shields.io/badge/Vanguard-Safe-2E7D32?style=flat-square&labelColor=1E293B)
[![License](https://img.shields.io/badge/License-Non--Commercial-8A6D3B?style=flat-square&labelColor=1E293B)](../../LICENSE)

<br />

[**Descargar instalador (.exe)**](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Setup.exe) · [Portable Admin](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Admin.exe) · [Portable Standard](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/LoL-Focus-Guard-Standard.exe)
<br />
<sub>Admin Mode compatible con juegos/emuladores UAC · Standard Mode sin UAC</sub>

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

**Ligero, limpio y con código disponible.** Mientras esperas cola o estás en selección de campeones, es normal responder mensajes o jugar a otra cosa sin que el cliente de LoL salte encima de tu pantalla.

`Ligero` · `Interfaz limpia` · `Instalación rápida` · `Bandeja del sistema`

<a id="features"></a>
## Funciones

- **Bloquea el robo de foco sin minimizar LoL**: Cuando aparece la partida o cambia la fase de selección, devuelve LoL justo detrás de la ventana que tenía encima (por ejemplo, `Otro juego -> Bloc de notas -> LoL` se mantiene detrás del Bloc), sin interrumpir lo que estás haciendo.
- **Distingue tus clics reales**: Hacer clic en la ventana de LoL, en la barra de tareas o cambiar con `Alt+Tab` / `Win` pasa con normalidad, con protección antbloqueo si vuelves a hacer clic.
- **Permiso automático tras la partida**: Al terminar la partida (por fase `EndOfGame` de LCU o al cerrarse `League of Legends.exe`), pausa temporalmente el bloqueo para mostrar las estadísticas finales.
- **Utilidades LCU integradas**: Incluye Auto-Accept opcional con retardo configurable, intercambio automático en banca de ARAM y reglas de hechizos D/F por campeón (desactivadas por defecto).
- **Interfaz trilingüe y bandeja del sistema**: Cambia en vivo entre inglés, chino tradicional y chino simplificado sin reiniciar y guarda tus ajustes en `%LocalAppData%\LoL-Focus-Guard\settings.json`.

<a id="how-it-works"></a>
## Cómo funciona

<div align="center">
  <img src="../architecture.svg" alt="Arquitectura de LoL Focus Guard" width="880" />
</div>

<br />

Observa los eventos de primer plano de Windows y, cuando `LeagueClientUx.exe` intenta tomar el foco por su cuenta, devuelve el foco a tu ventana activa y coloca LoL detrás de su capa anterior sin minimizarlo.

<details>
<summary>Detalles técnicos: anclaje Z-Order, detección de clics y API LCU</summary>

- **Anclaje Z-Order**: Registra las ventanas normales sobre `LeagueClientUx.exe` y restaura la posición con `SetWinEventHook` + `SetWindowPos` + `AttachThreadInput`.
- **Detección de intención**: Verifica clics reales (`GetAsyncKeyState` + `WindowFromPoint`) y `Alt+Tab` para no bloquear cambios manuales.
- **API HTTPS local de LCU**: Solo se conecta a `127.0.0.1` mediante los argumentos del cliente o `lockfile`.

</details>

<a id="editions"></a>
## Ediciones

| Edición | Elevación UAC | Apps normales | Juegos / Emuladores UAC | Ideal para |
| :--- | :---: | :---: | :---: | :--- |
| **Admin Mode** *(Recomendado)* | `requireAdministrator` | Compatible | **Compatible** | Juegos o emuladores ejecutados como administrador |
| **Standard Mode** | `asInvoker` (Sin UAC) | Compatible | Bloqueado (`Win32 Error 5`) | Uso general y apps sin privilegios elevados |

> [!TIP]
> **Instalador recomendado:** Ejecuta `LoL-Focus-Guard-Setup.exe` para elegir entre **Admin** o **Standard**, crear acceso directo en el escritorio y activar el inicio minimizado en la bandeja.

> [!NOTE]
> **Windows SmartScreen:** Al ser software gratuito sin certificado comercial de firma de código, Windows puede mostrar un aviso la primera vez. Haz clic en **Más información → Ejecutar de todas formas**.

<a id="security"></a>
## Seguridad, verificación y antivirus

- **Compilación transparente:** Cada lanzamiento es compilado desde el código público mediante **[GitHub Actions](https://github.com/imAdog231/LoL-Focus-Guard/actions)** e incluye [`SHA256SUMS.txt`](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest/download/SHA256SUMS.txt), enlaces a **VirusTotal** en las **[Release Notes](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** y certificados de **[GitHub Build Provenance](https://github.com/imAdog231/LoL-Focus-Guard/attestations)**.
- **Funciones principales (Compatible con Riot Vanguard):** Focus Guard y LCU operan 100% de forma externa: cero inyección DLL, cero lectura/escritura de memoria y cero simulación de entradas en el juego.
- **Chat rápido (Experimental, desactivado por defecto):** Solo registra teclas (`RegisterHotKey`) al activarse manualmente y usa `SendInput` únicamente cuando `League of Legends.exe` está en primer plano.

<details>
<summary>Por qué pueden ocurrir falsos positivos heurísticos y cómo verificar</summary>

- Este es software gratuito de código disponible sin certificado comercial de pago.
- Al usar APIs estándar de Windows (`SetWinEventHook`, `GetAsyncKeyState`, `SetWindowPos`) para detectar clics y restaurar el orden de ventanas, algunos antivirus pueden marcar falsos positivos heurísticos.
- Puedes comprobar los hashes con `Get-FileHash <archivo> -Algorithm SHA256`, revisar los enlaces de VirusTotal en **[GitHub Releases](https://github.com/imAdog231/LoL-Focus-Guard/releases/latest)** o compilar localmente con `.\build.ps1`.

</details>

<a id="license"></a>
## Licencia y uso comercial

- Publicado bajo **[PolyForm Noncommercial 1.0.0](../../LICENSE)** para uso personal, gratuito y educativo.
- **Uso comercial prohibido:** Sin permiso previo por escrito del autor, queda prohibida la venta, reventa, empaquetado de pago, integración en productos comerciales o cualquier fin lucrativo.
- **Colaboraciones comerciales:** Para licencias comerciales o integraciones a medida, contáctanos mediante [GitHub Issues](https://github.com/imAdog231/LoL-Focus-Guard/issues).

<a id="build"></a>
## Compilar desde el código fuente

<details>
<summary>Instrucciones de compilación local (.NET 8 SDK)</summary>

```powershell
# Requiere Windows x64 + .NET 8.0 SDK
.\build.ps1
```

Archivos generados en `dist/`:
- `dist/LoL-Focus-Guard-Standard.exe`
- `dist/LoL-Focus-Guard-Admin.exe`

</details>
