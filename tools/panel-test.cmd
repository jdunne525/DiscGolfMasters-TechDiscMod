@echo off
rem panel-test.cmd - check the on-screen throw stats without the game, without the
rem network and without a play token.
rem
rem   tools\panel-test.cmd
rem   tools\panel-test.cmd --print   (also prints the block a complete throw produces)
rem
rem Prints "== N passed, M failed ==" and exits 1 on any failure, like the reader test and
rem the control panel's --selftest. It runs src\TechDiscPanelCheck, which compiles the
rem plugin's own TechDiscThrowState.cs, TechDiscPayload.cs, MiniJson.cs and ServerClock.cs:
rem the mapping from a Tech Disc value to a game value, and the lines the panel prints.
rem
rem What it cannot reach is the pixels - the panel is a Unity Canvas - so the screenshot run
rem is still the check that they are drawn. plans\handoff-next-session.md says how.
setlocal
set "PROJ=%~dp0..\src\TechDiscPanelCheck"
set "DLL=%PROJ%\bin\Release\net8.0\TechDiscPanelCheck.dll"

dotnet build -c Release "%PROJ%"
if errorlevel 1 (
  echo Build failed. It needs the .NET SDK: dotnet --version
  exit /b 1
)

rem The dll goes through `dotnet`: a prompt does not wait for a windowed exe, and this is a
rem console run whose lines have to land before the prompt comes back.
dotnet "%DLL%" %*
exit /b %ERRORLEVEL%
