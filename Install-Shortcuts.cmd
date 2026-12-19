@echo off
setlocal
cd /d "%~dp0"
if not exist PicoHeadsetOnly.exe (
  call Build.cmd
  if errorlevel 1 exit /b 1
)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Shortcuts.ps1"
pause
