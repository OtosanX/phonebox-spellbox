@echo off
if "%~1"=="" (
  powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-SpellBox.ps1" -OfferLauncherSetup
) else (
  powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-SpellBox.ps1" %*
)
if errorlevel 1 (
  pause
  exit /b 1
)
