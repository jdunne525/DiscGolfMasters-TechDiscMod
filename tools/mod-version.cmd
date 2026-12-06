@echo off
rem The mod's version string, the one the installer and the plugin carry: 0.1.16+ca6fca8a
rem See tools\mod-version.ps1 for how the number is worked out (release tag + commits since,
rem plus the first 8 characters of the newest commit).
setlocal
set "HERE=%~dp0"
if "%1"=="-selftest" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%mod-version.ps1" -SelfTest
) else if "%1"=="-show" (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%mod-version.ps1" -Show
) else (
  powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%mod-version.ps1"
)
exit /b %ERRORLEVEL%
