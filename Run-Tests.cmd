@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /langversion:5 /platform:x64 /target:exe /main:Tests /out:RunTests.exe Tests.cs PicoHeadsetOnly.cs Display.cs StreamWatch.cs AppLanguage.cs
if errorlevel 1 exit /b 1
RunTests.exe
