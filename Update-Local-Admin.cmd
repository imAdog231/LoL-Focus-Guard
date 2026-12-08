@echo off
setlocal
set "ROOT=%~dp0"
if "%ROOT:~-1%"=="\" set "ROOT=%ROOT:~0,-1%"
cd /d "%ROOT%"

net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath 'powershell.exe' -Verb RunAs -WorkingDirectory '%ROOT%' -ArgumentList '-NoExit','-NoProfile','-ExecutionPolicy','Bypass','-File','%ROOT%\scripts\update-local.ps1','-Edition','Admin'"
    exit /b %errorlevel%
)

powershell -NoExit -NoProfile -ExecutionPolicy Bypass -File "%ROOT%\scripts\update-local.ps1" -Edition Admin
