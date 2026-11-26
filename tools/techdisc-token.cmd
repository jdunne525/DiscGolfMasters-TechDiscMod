@echo off
rem techdisc-token.cmd - where the TechDisc play token lives, and how to change it.
rem Runs tools\techdisc-token.ps1 with -ExecutionPolicy Bypass (works when script
rem execution is disabled, which is PowerShell's default) and passes arguments on:
rem
rem   tools\techdisc-token.cmd                       where it is, and when it expires
rem   tools\techdisc-token.cmd -Token "<token>"     store a new one
rem   tools\techdisc-token.cmd -FromClipboard       take it from the clipboard
rem   tools\techdisc-token.cmd -Clear               forget it
rem
rem The token is never printed - only its length, a fingerprint and its expiry.
rem
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0techdisc-token.ps1" %*
