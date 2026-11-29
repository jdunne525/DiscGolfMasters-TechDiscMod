@echo off
rem mod.cmd - put the mod in the game or take it out, callable from a prompt or by double-clicking.
rem It runs tools\mod.ps1 with -ExecutionPolicy Bypass, so it works on a machine where
rem PowerShell script execution is disabled (the default), and it passes its arguments on:
rem
rem   tools\mod.cmd status
rem   tools\mod.cmd install     installed means it loads: the Tech Disc throws the disc
rem   tools\mod.cmd uninstall
rem   tools\mod.cmd play-normal   the plugin's config back to the game's own play
rem
rem There is no on and no off: an installed mod loads. There is no throw-source switch either -
rem the Tech Disc throws whenever the plugin is loaded.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0mod.ps1" %*
