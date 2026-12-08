@echo off
chcp 65001 >nul
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
cd /d "%ROOT%"

set "PS_CMD=try { & '%ROOT%\scripts\update-local.ps1' -Edition Admin; if (-not $? -or ($LASTEXITCODE -and $LASTEXITCODE -ne 0)) { throw 'Update failed.' }; for ($i = 5; $i -ge 1; $i--) { Write-Host -NoNewline (([char]13) + '更新完成，將於 ' + $i + ' 秒後自動關閉...   ') -ForegroundColor Green; Start-Sleep -Seconds 1 }; Write-Host '' } catch { Write-Host $_ -ForegroundColor Red; Read-Host '更新失敗，請按 Enter 鍵關閉視窗'; exit 1 }"

net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath 'powershell.exe' -Verb RunAs -WorkingDirectory '%ROOT%' -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-Command',\"%PS_CMD%\""
    exit /b %errorlevel%
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "%PS_CMD%"
exit /b %errorlevel%
