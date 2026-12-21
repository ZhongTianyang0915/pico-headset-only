@echo off
setlocal
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /langversion:5 /platform:x64 /target:winexe /optimize+ /out:PicoHeadsetOnly.exe PicoHeadsetOnly.cs Display.cs StreamWatch.cs AppLanguage.cs
if errorlevel 1 (
  echo Build failed. Close the previous build and check the .NET Framework compiler.
  exit /b 1
)
echo Built PicoHeadsetOnly.exe
