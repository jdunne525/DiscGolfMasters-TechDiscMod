@echo off
rem loader.cmd - the shared Disc Golf Masters mod loader, from this mod's side.
rem
rem   tools\loader.cmd status          what the loader holds: both mods, their state, their files
rem   tools\loader.cmd install         bring the loader and this mod's plugin, register the record
rem   tools\loader.cmd enable|disable  this mod by default; -Mod coursestudio for the other one
rem   tools\loader.cmd uninstall       this mod's own files only, keeping the other mod loaded
rem   tools\loader.cmd install-offered put this mod back from the copy it left in the loader
rem   tools\loader.cmd gui             install or refresh the Disc Golf Masters Mod Manager and its shortcut
rem   tools\loader.cmd adopt           take over an install made before the loader repo existed
rem   tools\loader.cmd audit           the release gate: no member this build cannot answer
rem   tools\loader.cmd sync            the pinned loader library still matches the loader repo
rem
rem The loader owns the game folder's doorstop_config.ini and winhttp.dll; a mod never rewrites
rem another mod's loader file. Exit codes are the loader's - see tools\loader.ps1.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0loader.ps1" %*
exit /b %ERRORLEVEL%
