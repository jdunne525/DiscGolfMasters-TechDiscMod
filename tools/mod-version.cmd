@echo off
rem The mod's version string, the one the installer and the plugin carry, e.g. 0.1.16+ca6fca8a.
rem The scheme is in tools\mod-version.psm1 (release tag + the commits since it on the last
rem number, plus the first 8 characters of the newest commit); this runs tools\mod-version.ps1,
rem its command line. -selftest checks the scheme, -show prints the parts.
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
