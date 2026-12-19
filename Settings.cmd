@echo off
setlocal
cd /d "%~dp0"
if not exist PicoHeadsetOnly.exe (
  call Build.cmd
  if errorlevel 1 (
    pause
    exit /b 1
  )
)
start "" "%~dp0PicoHeadsetOnly.exe" settings
