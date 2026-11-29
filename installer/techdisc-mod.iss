; Tech Disc mod for Disc Golf Masters - the installer.
;
; One file you run: it finds where Disc Golf Masters is installed, puts the mod in that
; folder (BepInEx 6 + the plugin), writes the two files that make the game load it, and puts
; the control panel next to them with a shortcut to open it. Installed means working: the
; loader is switched on, so from the next launch your Tech Disc throws the disc. There is no
; "turn it on" box to tick and none to untick. Nothing else in the game folder is touched,
; and the setup program's own Uninstall takes out exactly what it added.
;
; Finding the game: Steam's own records, in the order a person would guess - the registry says
; where Steam is, Steam's libraryfolders.vdf says which libraries exist, and that library's
; appmanifest_2819400.acf names the install folder. If none of it turns up a shipped (IL2CPP)
; install, the folder page says so and asks for the folder. The same rules are in
; tools\dgm-paths.ps1 and src\TechDiscModGui\ModPaths.cs, so the installer, the command line
; and the panel cannot disagree about which game is meant.
;
; Built by tools\build-installer.ps1, which stages the payload folder this reads and then runs
; Inno Setup's compiler (ISCC, from Inno Setup 6 - https://jrsoftware.org/). The version comes
; from that script, which reads it from the plugin project - one place, not two.
;
;   tools\build-installer.cmd
;   -> _sandbox\installer-out\TechDiscMod-Setup-<version>.exe

#define AppName "Tech Disc mod for Disc Golf Masters"
; The version comes from tools\build-installer.ps1, which reads it from the plugin project -
; one place, so the setup program and the plugin it carries cannot disagree.
#ifndef AppVersion
  #error AppVersion must be defined: build this with tools\build-installer.ps1
#endif
#define PayloadDir "..\_sandbox\installer-payload"
#define OutDir "..\_sandbox\installer-out"

[Setup]
; A stable AppId: running the installer again upgrades the same entry instead of stacking a
; second "Tech Disc mod" in Add/Remove Programs.
AppId={{B2B7A9E4-5C1D-4F0A-8E6A-7D3C9B1E5A44}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Tech Disc mod
; What to install into: the game's own folder. DetectGameDir below looks the game up through
; Steam's records; when it finds nothing the fallback is a placeholder the user has to replace
; with the game folder - NextClick refuses any folder that is not the game, so a wrong guess
; cannot install anything.
DefaultDirName={code:DetectGameDir|{localappdata}\Programs\Disc Golf Masters}
DefaultGroupName=Tech Disc mod
DisableProgramGroupPage=yes
; The folder page always shows, with what was found already in it: the user confirms it or
; picks another folder. NextClick below refuses a folder that is not the game.
DisableDirPage=no
InfoBeforeFile=install-notes.txt
; The game usually lives in a user-owned Steam library, so no elevation is asked for. A library
; under Program Files is the exception: run this setup "as administrator" and it writes there.
PrivilegesRequired=lowest
; The game is a 64-bit build and its BepInEx payload is 64-bit, so the install runs in 64-bit
; mode: that is also what makes Steam's own 64-bit registry view readable below.
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayName={#AppName}
UninstallDisplayIcon={app}\TechDiscMod\TechDiscModGui.exe
Compression=LZMA2
SolidCompression=yes
WizardStyle=modern
OutputDir={#OutDir}
OutputBaseFilename=TechDiscMod-Setup-{#AppVersion}
DisableWelcomePage=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
; The panel and the shortcut always come with the mod, so the only extra left to choose is the
; Desktop shortcut - and it is ticked by default, because it is how the panel is opened again.
Name: "desktopicon"; Description: "Create a shortcut on the Desktop for the Tech Disc control panel"; GroupDescription: "Extras:"

[Files]
; The loader: a shim the game process loads, plus BepInEx 6 Unity.IL2CPP and the .NET 6
; coreclr it starts the game's IL2CPP domain with. doorstop_config.ini is written after these
; land, because its paths are only known once the folder is chosen.
Source: "{#PayloadDir}\game\winhttp.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\game\BepInEx\*"; DestDir: "{app}\BepInEx"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PayloadDir}\game\dotnet\*"; DestDir: "{app}\dotnet"; Flags: ignoreversion recursesubdirs createallsubdirs
; The switches, always: mod.cmd and the token script need no runtime.
Source: "{#PayloadDir}\tools\*"; DestDir: "{app}\TechDiscMod\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PayloadDir}\README-installed.txt"; DestDir: "{app}\TechDiscMod"; Flags: ignoreversion
; The control panel: the thing this install is for, so it is always installed.
Source: "{#PayloadDir}\panel\*"; DestDir: "{app}\TechDiscMod"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; The panel is what a person comes back to, so it gets the shortcut - in the Start menu
; always, and on the Desktop unless that box was unticked.
Name: "{group}\Tech Disc control panel"; Filename: "{app}\TechDiscMod\TechDiscModGui.exe"
Name: "{autodesktop}\Tech Disc control panel"; Filename: "{app}\TechDiscMod\TechDiscModGui.exe"; Tasks: desktopicon
Name: "{group}\Tech Disc mod - status"; Filename: "{app}\TechDiscMod\tools\mod.cmd"; Parameters: "status"

[Run]
; The panel opens when the install finishes. Inno Setup ticks a postinstall box on the finish
; page by default, and it is the only box there, so "open the panel" is ticked unless the
; person unticks it - which is the whole point of showing it. (The run list is not exposed to
; [Code], so this is Inno's own default rather than something this script forces; a screenshot
; of the finish page is what says it is ticked.)
Filename: "{app}\TechDiscMod\TechDiscModGui.exe"; Description: "Open the Tech Disc control panel (paste your Play token there)"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; Written by [Code] below, so the uninstaller has to be told about it.
Type: files; Name: "{app}\doorstop_config.ini"

[Code]
const
  GameExeName = 'Disc Golf Masters.exe';
  Il2CppDllName = 'GameAssembly.dll';
  SteamAppId = '2819400';
  DoorstopMarker = '# TechDiscInput doorstop config';

var
  DetectedDir: string;

function ValueAfterKey(const Line: string; const Key: string): string;
var
  Rest: string;
  P, Q1, Q2: Integer;
begin
  Result := '';
  P := Pos(Key, Line);
  if P = 0 then Exit;
  Rest := Copy(Line, P + Length(Key), Length(Line));
  Q1 := Pos('"', Rest);
  if Q1 = 0 then Exit;
  Rest := Copy(Rest, Q1 + 1, Length(Rest));
  Q2 := Pos('"', Rest);
  if Q2 = 0 then Exit;
  Result := Copy(Rest, 1, Q2 - 1);
end;

procedure AddDir(var Arr: TArrayOfString; const S: string);
var
  I: Integer;
  Known: Boolean;
begin
  if S = '' then Exit;
  Known := False;
  for I := 0 to GetArrayLength(Arr) - 1 do
    if CompareText(Arr[I], S) = 0 then
      Known := True;
  if not Known then begin
    SetArrayLength(Arr, GetArrayLength(Arr) + 1);
    Arr[GetArrayLength(Arr) - 1] := S;
  end;
end;

function SteamRegRoot(I: Integer): Integer;
begin
  case I of
    0: Result := HKLM64;
    1: Result := HKLM32;
    2: Result := HKCU;
  else
    Result := 0;
  end;
end;

procedure SteamInstallPaths(var Paths: TArrayOfString);
var
  I: Integer;
  S: string;
begin
  for I := 0 to 2 do begin
    S := '';
    if RegQueryStringValue(SteamRegRoot(I), 'SOFTWARE\Valve\Steam', 'InstallPath', S) then
      AddDir(Paths, S);
  end;
end;

procedure SteamLibraries(const SteamPath: string; var Libs: TArrayOfString);
var
  Lines: TArrayOfString;
  I: Integer;
  Vdf: string;
begin
  AddDir(Libs, SteamPath);
  Vdf := AddBackslash(SteamPath) + 'steamapps\libraryfolders.vdf';
  if LoadStringsFromFile(Vdf, Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      AddDir(Libs, ValueAfterKey(Lines[I], '"path"'));
end;

procedure DefaultLibraryRoots(var Libs: TArrayOfString);
var
  Roots: TArrayOfString;
  I: Integer;
begin
  SetArrayLength(Roots, 5);
  Roots[0] := 'C:\SteamLibrary';
  Roots[1] := 'D:\SteamLibrary';
  Roots[2] := 'E:\SteamLibrary';
  Roots[3] := 'F:\SteamLibrary';
  Roots[4] := 'C:\Program Files (x86)\Steam';
  for I := 0 to 4 do
    if DirExists(AddBackslash(Roots[I]) + 'steamapps') then
      AddDir(Libs, Roots[I]);
end;

function ShippedInstallInLibrary(const Library: string): string;
var
  Common, Acf, Installdir: string;
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := '';
  Common := AddBackslash(Library) + 'steamapps\common\';

  if FileExists(Common + 'Disc Golf Masters\' + GameExeName) then
    Result := Common + 'Disc Golf Masters';

  // Steam's own record of this app: its installdir survives a folder renamed after install
  Acf := AddBackslash(Library) + 'steamapps\appmanifest_' + SteamAppId + '.acf';
  if (Result = '') and LoadStringsFromFile(Acf, Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Installdir := ValueAfterKey(Lines[I], '"installdir"');
      if Installdir <> '' then
        if FileExists(Common + Installdir + '\' + GameExeName) then begin
          Result := Common + Installdir;
          Break;
        end;
    end;
end;

function DetectedGameDir: string;
var
  Paths, Libs: TArrayOfString;
  I: Integer;
  Dir: string;
begin
  Result := '';
  SteamInstallPaths(Paths);
  for I := 0 to GetArrayLength(Paths) - 1 do
    SteamLibraries(Paths[I], Libs);
  DefaultLibraryRoots(Libs);
  for I := 0 to GetArrayLength(Libs) - 1 do begin
    Dir := ShippedInstallInLibrary(Libs[I]);
    if (Dir <> '') and FileExists(AddBackslash(Dir) + Il2CppDllName) then begin
      Result := Dir;
      Break;
    end;
  end;
end;

function DetectGameDir(Param: string): string;
begin
  Result := DetectedDir;
end;

function GameDirProblem(const Dir: string): string;
begin
  Result := '';
  if Dir = '' then begin
    Result := 'No folder was chosen.';
    Exit;
  end;
  if not FileExists(AddBackslash(Dir) + GameExeName) then begin
    Result := Dir + #13#10#10 + 'holds no ' + GameExeName + '. Choose the folder Steam installed' +
      ' Disc Golf Masters into - it is the one holding the game''s exe.';
    Exit;
  end;
  if not FileExists(AddBackslash(Dir) + Il2CppDllName) then begin
    Result := Dir + #13#10#10 + 'holds no ' + Il2CppDllName + ', so it is not the shipped IL2CPP' +
      ' build of Disc Golf Masters. This mod loads that build only.';
    Exit;
  end;
end;

function InitializeSetup: Boolean;
var
  Problem: string;
begin
  DetectedDir := DetectedGameDir;
  Result := True;
  // The wizard asks for the folder when it has to (see NextClick). A run with /DIR has no
  // wizard to ask in, so a folder that is not the game is refused there instead of installed
  // into.
  if ParamCount() > 0 then begin
    Problem := '';
    try
      Problem := GameDirProblem(ExpandConstant('{app}'));
    except
      Problem := '';   // {app} not settled yet - the wizard's own check still runs
    end;
    if Problem <> '' then begin
      Log(Problem);
      MsgBox(Problem, mbError, MB_OK);
      Result := False;
    end;
  end;
end;

procedure InitializeWizard;
begin
  if DetectedDir <> '' then begin
    WizardForm.InfoBeforeMemo.Lines.Add('');
    WizardForm.InfoBeforeMemo.Lines.Add('Found the game at: ' + DetectedDir);
  end else begin
    WizardForm.InfoBeforeMemo.Lines.Add('');
    WizardForm.InfoBeforeMemo.Lines.Add('No Disc Golf Masters install was found through Steam on' +
      ' this machine. Choose the folder on the next page - the one holding ' + GameExeName + '.');
  end;
end;

function NextClick(CurPageID: Integer): Boolean;
var
  Problem: string;
begin
  Result := True;
  if CurPageID = wpSelectDir then begin
    Problem := GameDirProblem(WizardDirValue);
    if Problem <> '' then begin
      MsgBox(Problem, mbError, MB_OK);
      Result := False;
    end;
  end;
end;

procedure WriteDoorstopIni;
var
  App, LineEnding, Text: string;
begin
  App := AddBackslash(ExpandConstant('{app}'));
  LineEnding := #13#10;
  Text := DoorstopMarker + ' (written by TechDiscMod-Setup {#AppVersion})' + LineEnding +
    '[General]' + LineEnding +
    'enabled = true' + LineEnding +
    'target_assembly=' + App + 'BepInEx\core\BepInEx.Unity.IL2CPP.dll' + LineEnding +
    'redirect_output_log = false' + LineEnding +
    'boot_config_override =' + LineEnding +
    'ignore_disable_switch = false' + LineEnding +
    LineEnding +
    '[UnityMono]' + LineEnding +
    'dll_search_path_override =' + LineEnding +
    'debug_enabled = false' + LineEnding +
    'debug_address = 127.0.0.1:10000' + LineEnding +
    'debug_suspend = false' + LineEnding +
    LineEnding +
    '[Il2Cpp]' + LineEnding +
    'coreclr_path=' + App + 'dotnet\coreclr.dll' + LineEnding +
    'corlib_dir=' + App + 'dotnet' + LineEnding;
  if not SaveStringToFile(ExpandConstant('{app}\doorstop_config.ini'), Text, False) then
    MsgBox('Could not write ' + ExpandConstant('{app}\doorstop_config.ini') +
      '. The mod will not load until that file is there.', mbError, MB_OK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  // Installed means loaded: the loader's switch is written true and nothing else.
  if CurStep = ssPostInstall then
    WriteDoorstopIni;
end;

