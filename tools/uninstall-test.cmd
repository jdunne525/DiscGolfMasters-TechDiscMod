@echo off
rem uninstall-test.cmd - check that taking the mod out of a game folder says what it did.
rem
rem   tools\uninstall-test.cmd
rem
rem Prints "== N passed, M failed ==" and exits 1 on any failure, like tools\panel-test.cmd and
rem tools\techdisc-reader-test.sh. It runs tools\uninstall-test.ps1, which builds a scratch folder
rem shaped like an install and holds tools\uninstall-mod.ps1 to the three states a game folder can
rem be left in: installed, half uninstalled with a winhttp.dll and no doorstop_config.ini, and a
rem file that will not delete because a process holds it. Nobody's real game folder is touched.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall-test.ps1" %*
exit /b %ERRORLEVEL%
