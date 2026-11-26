@echo off
rem mod.cmd - the mod's on/off switch, callable from a prompt or by double-clicking.
rem It runs tools\mod.ps1 with -ExecutionPolicy Bypass, so it works on a machine where
rem PowerShell script execution is disabled (the default), and it passes its arguments on:
rem
rem   tools\mod.cmd status
rem   tools\mod.cmd install
rem   tools\mod.cmd enable
rem   tools\mod.cmd disable
rem   tools\mod.cmd uninstall
rem   tools\mod.cmd techdisc-on | techdisc-off   which source throws at the next launch
rem   tools\mod.cmd play-normal   the plugin's config back to the game's own play
rem
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0mod.ps1" %*
