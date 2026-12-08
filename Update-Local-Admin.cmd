@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
cd /d "%ROOT%"

set "PS_CMD=try { & '%ROOT%\scripts\update-local.ps1' -Edition Admin; if (-not $? -or ($LASTEXITCODE -and $LASTEXITCODE -ne 0)) { throw 'Update failed.' } } catch { Write-Host $_ -ForegroundColor Red; Read-Host 'Press Enter to close'; exit 1 }"

net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath 'powershell.exe' -Verb RunAs -WorkingDirectory '%ROOT%' -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-Command',\"%PS_CMD%\""
    exit /b %errorlevel%
)

powershell -NoProfile -ExecutionPolicy Bypass -Command "%PS_CMD%"
exit /b %errorlevel%
