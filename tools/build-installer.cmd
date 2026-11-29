@echo off
rem Build the installer you hand to somebody: _sandbox\installer-out\TechDiscMod-Setup-<version>.exe
rem See tools\build-installer.ps1 for what it stages and what it needs.
setlocal
set "HERE=%~dp0"
if "%1"=="" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%build-installer.ps1"
) else (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%build-installer.ps1" -Version %1
)
exit /b %ERRORLEVEL%
