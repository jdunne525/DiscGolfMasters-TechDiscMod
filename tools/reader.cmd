@echo off
rem reader.cmd - the TechDisc API at the command line, before you start a session.
rem It is the same code the plugin runs (MiniJson, ServerClock, TechDiscTokenStore,
rem TechDiscPayload are compiled into both), so what it prints is what the game sees.
rem
rem   tools\reader.cmd time          the server's clock, and how far this PC is off it
rem   tools\reader.cmd discs         your disc presets
rem   tools\reader.cmd latest        your newest throw (204 = none)
rem   tools\reader.cmd watch         keep listening for throws you make
rem   tools\reader.cmd token         where the play token is and when it expires
rem
rem Needs the .NET SDK (dotnet). Nothing here prints the play token.
rem
dotnet run --project "%~dp0..\src\TechDiscReader" -c Release -- %*
