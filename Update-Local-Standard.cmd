@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
cd /d "%ROOT%"

set "PS_CMD=try { & '%ROOT%\scripts\update-local.ps1' -Edition Standard; if (-not $? -or ($LASTEXITCODE -and $LASTEXITCODE -ne 0)) { throw 'Update failed.' }; for ($i = 5; $i -ge 1; $i--) { Write-Host -NoNewline (([char]13) + 'Update completed. Closing in ' + $i + 's...   ') -ForegroundColor Green; Start-Sleep -Seconds 1 }; Write-Host '' } catch { Write-Host $_ -ForegroundColor Red; Read-Host 'Update failed. Press Enter to close'; exit 1 }"

powershell -NoProfile -ExecutionPolicy Bypass -Command "& ([ScriptBlock]::Create($env:PS_CMD))"
exit /b %errorlevel%
