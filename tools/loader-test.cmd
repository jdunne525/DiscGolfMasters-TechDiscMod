@echo off
rem loader-test.cmd - check the shared mod loader from this mod's side, on a scratch folder.
rem
rem   tools\loader-test.cmd
rem
rem Prints "== N passed, M failed ==" and exits 1 on any failure. Nobody's real game folder is
rem touched: tools\loader-test.ps1 builds scratch game and deploy folders and holds tools\loader.ps1
rem to both install orders, enable/disable of each mod alone, uninstall of each alone, uninstall of
rem both, a dry run, a foreign doorstop configuration, an install made the old way, the exit codes,
rem the pinned loader library, and the interop audit.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0loader-test.ps1" %*
exit /b %ERRORLEVEL%
