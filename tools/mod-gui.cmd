@echo off
rem mod-gui.cmd - the Tech Disc mod's control panel, double-clickable or runnable from a
rem prompt. It builds the panel if it has not been built yet, so a fresh clone works with
rem one double-click. Needs the .NET SDK (the same SDK every build here needs).
rem
rem   tools\mod-gui.cmd              open the window
rem   tools\mod-gui.cmd --status     what is where, and what the next launch does
rem   tools\mod-gui.cmd --check-key  read the stored key and ask the API whether it works
rem   tools\mod-gui.cmd --selftest   the panel's own checks (no game, no network)
rem
rem A window needs the exe; a console run goes through `dotnet` with the dll, because a
rem windowed exe launched from a prompt is not waited for and its lines would land after
rem the prompt came back.
setlocal
set "PROJ=%~dp0..\src\TechDiscModGui"
set "EXE=%PROJ%\bin\Release\net8.0-windows\TechDiscModGui.exe"
set "DLL=%PROJ%\bin\Release\net8.0-windows\TechDiscModGui.dll"

if not exist "%EXE%" (
  echo Building the panel - once, not every start...
  dotnet build -c Release "%PROJ%"
  if errorlevel 1 (
    echo Build failed. It needs the .NET SDK: dotnet --version
    exit /b 1
  )
)

if "%1"=="" (
  start "" "%EXE%"
) else (
  dotnet "%DLL%" %*
  exit /b %ERRORLEVEL%
)
