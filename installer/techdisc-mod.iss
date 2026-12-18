; Tech Disc mod for Disc Golf Masters - the installer.
;
; One file you run: it finds where Disc Golf Masters is installed, puts the mod's own files in
; the mod's folder (C:\Games\DiscGolfMasters_TechDiscMod unless another folder is chosen) -
; BepInEx 6 + the plugin + the .NET 6 coreclr it starts the game's domain with - and gives the
; game folder the two files that make the game load them: winhttp.dll, the loader the game
; process picks up, and doorstop_config.ini, which names that loader and switches it on. The
; control panel goes into the mod folder next to them, with a shortcut to open it. Installed
; means working: the loader is switched on, so from the next launch your Tech Disc throws the
; disc. Nothing else in the game folder is touched, and the setup program's own Uninstall takes
; out exactly what it added - the game folder's two files included. It refuses to start while
; Disc Golf Masters is running: a running game holds winhttp.dll, and Inno carries on past a
; file it cannot delete, which would leave the game folder with a loader and nothing left to
; go back for it.
;
; Why the mod's files sit outside the game folder: the game only loads the shim from its own
; folder, and everything else is read from wherever doorstop_config.ini points - which is how
; tools\install-mod.ps1 has always staged a repo build, from _sandbox\deploy-il2cpp. The game
; folder stays two files bigger, a game update cannot quietly drop the mod's files, and the
; mod is one folder that can be replaced whole.
;
; Finding the game: Steam's own records, in the order a person would guess - the registry says
; where Steam is, Steam's libraryfolders.vdf says which libraries exist, and that library's
; appmanifest_2819400.acf names the install folder. If none of it turns up a shipped (IL2CPP)
; install, the game page says so and asks for the folder. The same rules are in
; tools\dgm-paths.ps1 and src\TechDiscModGui\ModPaths.cs, so the installer, the command line
; and the panel cannot disagree about which game is meant. The folder chosen is written to
; <mod folder>\TechDiscMod\game-folder.txt, so the panel and mod.cmd know which game this
; install wired even on a machine whose Steam registry says nothing.
;
; Built by tools\build-installer.ps1, which stages the payload folder this reads and then runs
; Inno Setup's compiler (ISCC, from Inno Setup 6 - https://jrsoftware.org/). The version comes
; from that script, which works it out with tools\mod-version.ps1 and hands it to the plugin build
; as well, so the file name, the version the game logs and this setup program are one version.
;
;   tools\build-installer.cmd
;   -> installer\TechDiscMod-Setup-<version>.exe  (this folder)
;
; tools\mod-version.cmd prints the version on its own, and tools\mod-version.ps1 -SelfTest checks
; how it is worked out.

#define AppName "Tech Disc mod for Disc Golf Masters"
; The version comes from tools\build-installer.ps1, which takes it from tools\mod-version.ps1 -
; one place, so the setup program and the plugin it carries cannot disagree. It reads like
; 0.1.16+ca6fca8a: the build number the release tag handed out, plus the commits since that tag,
; then the first 8 characters of the commit this was built from. The plugin dll in the payload
; carries the same string, and build-installer.ps1 refuses to compile a setup program whose
; version is not the plugin's.
#ifndef AppVersion
  #error AppVersion must be defined: build this with tools\build-installer.ps1
#endif
#define PaddedVersion AppVersion + '+0'
#define AppVersionNumeric Copy(PaddedVersion, 1, Pos('+', PaddedVersion) - 1)
; The numeric part of the same version (0.1.16 above), which is all a setup program's file
; version info can hold - that field takes no text, so the commit part comes off it here. The
; '+' is put on the end so the cut point always exists, whether or not the version carries a
; commit. A version with no numeric part at all is refused by tools\build-installer.ps1 rather
; than by a compile error here.
; Where the mod's own files go when the person does not pick another folder. Named for the mod,
; not for the game: the game folder is given only winhttp.dll and doorstop_config.ini, which
; point back here.
#define ModHomeDefault "C:\Games\DiscGolfMasters_TechDiscMod"
#define PayloadDir "..\_sandbox\installer-payload"
; The compiled setup program is written next to this script, in the repo's installer folder.
; SourcePath is the folder holding this .iss, with its trailing backslash.
#define OutDir AddBackslash(SourcePath)

[Setup]
; A stable AppId: running the installer again upgrades the same entry instead of stacking a
; second "Tech Disc mod" in Add/Remove Programs.
AppId={{B2B7A9E4-5C1D-4F0A-8E6A-7D3C9B1E5A44}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Tech Disc mod
; What to install into: the mod's own folder. The game is found separately (DetectGameDir in
; [Code] below) and gets two files that point here; the game page shows what was found and
; NextClick refuses a folder that is not the game, so a wrong guess cannot install anything.
DefaultDirName={#ModHomeDefault}
; Always offer that folder, even on a machine where an earlier build installed this AppId into
; the game folder. Inno's UsePreviousAppDir would otherwise hand back the previously installed
; path as the default, and the default this setup promises is the mod's own folder.
UsePreviousAppDir=no
DefaultGroupName=Tech Disc mod
DisableProgramGroupPage=yes
; The folder page always shows, with the default already in it: the user confirms it or picks
; another folder. The game folder is confirmed on the page after it.
DisableDirPage=no
InfoBeforeFile=install-notes.txt
; The game usually lives in a user-owned Steam library, so no elevation is asked for. A library
; under Program Files - or a C:\ root that will not hand out a folder - is the exception: run
; this setup "as administrator" and it writes there.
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
; Windows reads these out of the setup file's own properties, so "0.1.16" is what a folder shows
; beside the name that carries the commit too. This version of Inno Setup accepts no preprocessor
; conditionals inside a section, which is why the number above is always there rather than
; wrapped in one.
VersionInfoVersion={#AppVersionNumeric}
VersionInfoProductVersion={#AppVersionNumeric}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
; The built-in folder page picks the mod's folder, not the game's, so its words say so.
SelectDirDesc=Where the mod's files go
SelectDirLabel3=Setup will put the mod's files - the loader, the plugin and the control panel - in the following folder.
SelectDirBrowseLabel=To continue, click Next. To choose a different folder, click Browse. The game itself is picked on the next page; it is given two files that point at this folder.

[Tasks]
; The panel and its Start menu shortcut always come with the mod, and so does the mod manager's
; Desktop shortcut - the manager is the point of entry to the mods, so it is not this box's to
; choose (a silent install, or one run with a cleared /TASKS list, would otherwise leave the
; Desktop with no way into the mods). What this box chooses is the control panel's Desktop
; shortcut, and it is ticked by default, because it is how the panel is opened again.
Name: "desktopicon"; Description: "Create a shortcut on the Desktop for the Tech Disc control panel"; GroupDescription: "Extras:"

[Files]
; The mod's own folder holds everything: the loader shim (a copy of it goes to the game below),
; BepInEx 6 Unity.IL2CPP, and the .NET 6 coreclr it starts the game's IL2CPP domain with.
; doorstop_config.ini is written after these land, because its paths are only known once both
; folders are chosen.
Source: "{#PayloadDir}\mod\winhttp.dll"; DestDir: "{app}"; Flags: ignoreversion; Check: ThisSetupBringsTheLoader
Source: "{#PayloadDir}\mod\BepInEx\*"; DestDir: "{app}\BepInEx"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ThisSetupBringsTheLoader
Source: "{#PayloadDir}\mod\dotnet\*"; DestDir: "{app}\dotnet"; Flags: ignoreversion recursesubdirs createallsubdirs; Check: ThisSetupBringsTheLoader
; The plugin and its config again, beside the panel: when the game already answers with a loader
; another mod brought, the folder above is not installed at all and this mod's plugin is carried to
; that loader instead. Nothing here is a second copy of a loader; it is this mod's own two files,
; kept where the install can reach them whatever the game already has.
Source: "{#PayloadDir}\mod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll"; DestDir: "{app}\TechDiscMod\payload"; Flags: ignoreversion skipifsourcedoesntexist
Source: "{#PayloadDir}\mod\BepInEx\config\com.techdisc.input.cfg"; DestDir: "{app}\TechDiscMod\payload"; Flags: ignoreversion skipifsourcedoesntexist
; The shim the game process actually loads: the game's own folder, which is not the folder
; above. Skipped when both are the same folder - an install standing inside the game - and skipped
; when the game already answers with another mod's loader, whose shim is already lying there.
Source: "{#PayloadDir}\mod\winhttp.dll"; DestDir: "{code:GameFolder}"; Flags: ignoreversion; Check: GameFolderGetsNoLoader
; The switches, always: mod.cmd and the token script need no runtime.
Source: "{#PayloadDir}\tools\*"; DestDir: "{app}\TechDiscMod\tools"; Flags: ignoreversion recursesubdirs createallsubdirs
; The pinned mod loader library, beside the tools rather than inside them: the installed tools look
; for vendor\mod-loader at the parent of their own folder, the same place the repo's tools do, and
; it is what lets loader.cmd run from an install made by this setup.
Source: "{#PayloadDir}\vendor\*"; DestDir: "{app}\TechDiscMod\vendor"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#PayloadDir}\README-installed.txt"; DestDir: "{app}\TechDiscMod"; Flags: ignoreversion
; The control panel: the thing this install is for, so it is always installed.
Source: "{#PayloadDir}\panel\*"; DestDir: "{app}\TechDiscMod"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
; The panel is what a person comes back to, so it gets the shortcut - in the Start menu
; always, and on the Desktop unless that box was unticked. The shortcut is named for the game
; and the mod rather than for the panel alone, because a Desktop holding several mods reads by
; that name; it still opens the Tech Disc control panel.
Name: "{group}\DGM tech disc mod control panel"; Filename: "{app}\TechDiscMod\TechDiscModGui.exe"
Name: "{autodesktop}\DGM tech disc mod control panel"; Filename: "{app}\TechDiscMod\TechDiscModGui.exe"; Tasks: desktopicon
Name: "{group}\Tech Disc mod - status"; Filename: "{app}\TechDiscMod\tools\mod.cmd"; Parameters: "status"

[Run]
; The install recorded on the mod loader, by the loader's own tool. That writes this mod's entry
; in the loader's registry - name, version, plugin dll, and the config and log that belong to it -
; and it writes the ini again as the loader's own file, which carries the loader's marker beside
; ours and both switches the loader needs. Hidden, and it waits: recording an install is not
; something to choose. If it cannot run - a game up and holding the loader - the ini this setup
; wrote above still loads the mod, and the panel's Install button records it later.
Filename: "{app}\TechDiscMod\tools\loader.cmd"; Parameters: "{code:LoaderRecordArgs}"; StatusMsg: "Recording this install on the mod loader"; Flags: runhidden waituntilterminated
; The panel opens when the install finishes. Inno Setup ticks a postinstall box on the finish
; page by default, and it is the only box there, so "open the panel" is ticked unless the
; person unticks it - which is the whole point of showing it. (The run list is not exposed to
; [Code], so this is Inno's own default rather than something this script forces; a screenshot
; of the finish page is what says it is ticked.)
Filename: "{app}\TechDiscMod\TechDiscModGui.exe"; Description: "Open the Tech Disc control panel (paste your Play token there)"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; The ini this setup writes into {app} when the mod folder was chosen inside the game, and the
; panel and tools folder it writes into {app} in both layouts. Those are ours and go by name.
;
; BepInEx, dotnet and the mod's own folder are NOT deleted by folder here. BepInEx loads every
; plugin dll in its plugin folder, subfolders included, and another mod can be loaded through this
; loader on purpose - Course Studio installs itself into this mod's BepInEx when this mod installed
; the loader first, and its courses and imported maps sit beside its dll, gigabytes of files this
; setup never wrote. Whether anything else loads through this loader is only known at uninstall
; time, which is what CurUninstallStepChanged below asks, and that answer decides whether the
; loader's folders are swept or left where they are. Nothing else is ever deleted by folder: the
; game's own files are only removed by the install log, which knows exactly the two it put down.
Type: files; Name: "{app}\doorstop_config.ini"
Type: filesandordirs; Name: "{app}\TechDiscMod"

[Code]
const
  GameExeName = 'Disc Golf Masters.exe';
  Il2CppDllName = 'GameAssembly.dll';
  SteamAppId = '2819400';
  DoorstopMarker = '# TechDiscInput doorstop config';
  LoaderMarker = '# Disc Golf Masters mod loader doorstop config';
  LoaderRegistryName = 'loader-mods.json';
  GameRecordName = 'game-folder.txt';
  // Which loader this install loaded its plugin onto, when that is not this mod's own folder: the
  // game answered with a loader another mod had brought. Named here because the uninstall cannot
  // ask the wizard - it is gone by then - and the plugin dll it put on that loader is not in this
  // setup's install log, so only the loader itself knows how to take it back out.
  LoaderHomeRecordName = 'loader-home.txt';
  // The mod loader's own manager shortcut. The loader writes it - its name, its folder, its target -
  // and records it in loader-mods.json, so loader.cmd uninstall removes it. This uninstall meets the
  // same file when a person goes through Add/Remove Programs instead: it is named here so a removed
  // loader does not leave a shortcut pointing at a file that is gone.
  LoaderShortcutName = 'Disc Golf Masters Mod Manager.lnk';
  // The name this window was installed under before it was named for the game. An install made then
  // leaves the file behind, and a Start Menu holding it opens nothing: it is retired beside the new
  // one rather than left beside it.
  LegacyLoaderShortcutName = 'Disc Golf Masters Mod Loader.lnk';
  // The folder that shortcut sits in is the loader's own, named for the game rather than for either
  // mod: whichever mod is installed first writes it, and the mod installed second finds the manager
  // already there. A shortcut in one mod's Start Menu group would read as that mod's file.
  LoaderShortcutFolder = 'Disc Golf Masters';
  PluginDllName = 'TechDiscInput.Il2Cpp.dll';
  // This mod's own settings file, named because the install onto another mod's loader hands it to the
  // loader to place: the loader writes it only where that loader has none of ours, and this mod's
  // uninstall keeps it - the play token somebody pasted is theirs to keep through a reinstall.
  ConfigFileName = 'com.techdisc.input.cfg';

var
  DetectedDir: string;
  GameDirValue: string;
  RecordedGame: string;
  GamePage: TInputDirWizardPage;
  // Another mod's plugin dlls found in this loader's plugin folder, read at the start of the
  // uninstall - before anything is deleted - because the answer decides what may be swept.
  SharedLoaderDlls: string;
  // The same question answered from the mod loader's own registry, which names each mod, its
  // version and the files that belong to it. The dlls are the witness when nothing is recorded;
  // the registry is the witness when it is, and it is what the setup shows a person.
  SharedLoaderMods: string;
  // The loader the game already answers with when this setup runs, if it is not the folder this
  // setup installs into. Read before any file is copied, because it decides what is copied at all:
  // a mod onto somebody else's loader brings its plugin and its own files, not a second loader.
  SharedLoaderRoot: string;

// One directory up. ExtractFilePath answers with a trailing separator only when the path had one,
// so the separator is removed first and the last name is dropped as the file it is.
function ParentDir(const Path: string): string;
begin
  Result := RemoveBackslashUnlessRoot(ExtractFilePath(Path));
end;

// A key from a doorstop ini, on either spelling ('key = value' or 'key=value'). A comment line that
// happens to name the key is not a setting: its name carries the '#' that opens it.
function IniValue(const Ini: string; const Key: string): string;
var
  Lines: TArrayOfString;
  I: Integer;
  Line: string;
  P: Integer;
begin
  Result := '';
  if not LoadStringsFromFile(Ini, Lines) then Exit;
  for I := 0 to GetArrayLength(Lines) - 1 do begin
    Line := Trim(Lines[I]);
    P := Pos('=', Line);
    if P = 0 then Continue;
    if CompareText(Trim(Copy(Line, 1, P - 1)), Key) <> 0 then Continue;
    Result := Trim(Copy(Line, P + 1, Length(Line)));
    Break;
  end;
end;

// The folder the game's doorstop ini starts, when that folder really is a loader: the assembly the
// ini names exists, and a plugin folder sits beside it. '' when the game has no ini, no loader,
// or an ini that starts something this setup knows nothing about.
function GameLoaderRoot(const Game: string): string;
var
  Core, Root: string;
  Rooted: Boolean;
begin
  Result := '';
  Core := IniValue(AddBackslash(Game) + 'doorstop_config.ini', 'target_assembly');
  if Core = '' then Exit;
  // A path written beside the ini is relative to the game folder, not to wherever the setup is
  // standing. 'X:\...' and '\...' are absolute; anything else is the game folder's own.
  Rooted := (Length(Core) >= 2) and ((Core[2] = ':') or (Core[1] = ''));
  if not Rooted then Core := Game + '' + Core;
  if not FileExists(Core) then Exit;
  Root := ParentDir(ParentDir(ParentDir(Core)));
  if (Root = '') or (not DirExists(AddBackslash(Root) + 'BepInEx\plugins')) then Exit;
  Result := Root;
end;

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

// The game this install wires, for {code:...} in [Files] and [UninstallDelete].
function GameFolder(Param: string): string;
begin
  Result := GameDirValue;
end;

// Where the mod loader's manager shortcut lives: the loader's own folder under the Start Menu's
// Programs, which is where the loader puts it when nothing names a folder. Both mods write the same
// file into the same folder, so the second install finds the one shortcut rather than adding another.
function LoaderShortcutDir: string;
begin
  Result := AddBackslash(ExpandConstant('{userprograms}')) + LoaderShortcutFolder;
end;

function GameFolderIsNotModFolder: Boolean;
begin
  Result := CompareText(GameDirValue, RemoveBackslashUnlessRoot(ExpandConstant('{app}'))) <> 0;
end;

// Whether this install is the one that brings the loader. It is not when the game already answers
// with a loader that another mod brought - Course Studio's, say - and that loader is not the folder
// this setup installs into. Then the loader's files are that loader's, and copying a second BepInEx
// beside it would leave a loader nobody starts.
function ThisSetupBringsTheLoader: Boolean;
begin
  Result := SharedLoaderRoot = '';
end;

// The game's own folder gets this setup's shim only when the game has no loader to keep: an install
// standing inside the game writes nothing beside itself, and an install onto another mod's loader
// leaves that loader's shim where it is.
function GameFolderGetsNoLoader: Boolean;
begin
  Result := GameFolderIsNotModFolder and ThisSetupBringsTheLoader;
end;

// What the game answers with, asked before anything is written. '' when the game has no loader, and
// when its loader is this setup's own folder.
function SharedLoaderForInstall: string;
var
  Root: string;
begin
  Result := '';
  if GameDirValue = '' then Exit;
  Root := GameLoaderRoot(RemoveBackslashUnlessRoot(GameDirValue));
  if Root = '' then Exit;
  if CompareText(Root, RemoveBackslashUnlessRoot(ExpandConstant('{app}'))) = 0 then Exit;
  Result := Root;
end;

procedure WriteGameRecord;
var
  ModHome: string;
begin
  // Which game this install wired, so the panel and mod.cmd can answer it without Steam's records.
  ModHome := AddBackslash(ExpandConstant('{app}'));
  if not SaveStringToFile(ModHome + 'TechDiscMod\' + GameRecordName,
      GameDirValue + #13#10, False) then
    Log('Could not write the record of the game folder in ' + ModHome + 'TechDiscMod');
end;

// Named in nothing: the folder this setup created is swept in code, at usPostUninstall, where
// whether another mod loads through this loader is known. What is left there is left on purpose.
function UninstallModHome: string;
begin
  Result := RemoveBackslashUnlessRoot(ExpandConstant('{app}'));
end;

// The folder the plugin loads from, at uninstall time: this setup's own folder when it brought the
// loader, and the loader it installed onto when it did not. Named in the record this setup leaves,
// because the wizard is gone by then and the plugin dll sitting in that other folder is not in this
// setup's install log - only the loader's own uninstall can take it out.
function UninstallLoaderHome: string;
var
  Lines: TArrayOfString;
  I: Integer;
  Line: string;
begin
  Result := '';
  if LoadStringsFromFile(AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\' + LoaderHomeRecordName,
      Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Line := Trim(Lines[I]);
      if Line <> '' then begin
        Result := RemoveBackslashUnlessRoot(Line);
        Break;
      end;
    end;
  if (Result = '') or (not FileExists(AddBackslash(Result) + LoaderRegistryName)) then
    Result := UninstallModHome();
end;

// The plugin dlls in one folder, appended to Names: this mod's own dll is skipped, and a dll
// standing in a folder of its own is named by that folder as well, because that folder is where
// that mod's own courses and maps live. Subfolders are walked down to Depth, because BepInEx
// loads a plugin dll from a subfolder too and that is where a plugin that brings its own course
// data puts its dll.
procedure PluginDllNamesIn(const Dir: string; const PluginsDir: string; var Names: string;
  Depth: Integer);
var
  Rec: TFindRec;
  Full: string;
begin
  if FindFirst(AddBackslash(Dir) + '*.dll', Rec) then begin
    try
      repeat
        Full := AddBackslash(Dir) + Rec.Name;
        if FileExists(Full) and (CompareText(Rec.Name, PluginDllName) <> 0) then begin
          if CompareText(Dir, PluginsDir) <> 0 then
            Names := Names + ExtractFileName(Dir) + '\ ' + Rec.Name + ', '
          else
            Names := Names + Rec.Name + ', ';
        end;
      until not FindNext(Rec);
    finally
      FindClose(Rec);
    end;
  end;
  if Depth <= 0 then Exit;
  if not FindFirst(AddBackslash(Dir) + '*', Rec) then Exit;
  try
    repeat
      Full := AddBackslash(Dir) + Rec.Name;
      if (Rec.Name <> '.') and (Rec.Name <> '..') and DirExists(Full) then
        PluginDllNamesIn(Full, PluginsDir, Names, Depth - 1);
    until not FindNext(Rec);
  finally
    FindClose(Rec);
  end;
end;

// A quoted value in the loader's registry line for that key: '"id":  "techdiscmod"'. Empty when
// the line holds no such value.
function QuotedValueAfter(const Line: string; const Key: string): string;
var
  Rest: string;
  P, Q1, Q2: Integer;
begin
  Result := '';
  P := Pos('"' + Key + '"', Line);
  if P = 0 then Exit;
  Rest := Copy(Line, P + Length(Key) + 2, Length(Line));
  Q1 := Pos('"', Rest);
  if Q1 = 0 then Exit;
  Rest := Copy(Rest, Q1 + 1, Length(Rest));
  Q2 := Pos('"', Rest);
  if Q2 = 0 then Exit;
  Result := Copy(Rest, 1, Q2 - 1);
end;

// An unquoted value in that line - '"enabled":  true'. Read as its word, because the loader's
// JSON writes a bool bare.
function BareValueAfter(const Line: string; const Key: string): string;
var
  Rest, Value: string;
  Start, P: Integer;
begin
  Result := '';
  P := Pos('"' + Key + '"', Line);
  if P = 0 then Exit;
  Rest := Copy(Line, P + Length(Key) + 2, Length(Line));
  Start := 1;
  while (Start <= Length(Rest)) and ((Rest[Start] = ' ') or (Rest[Start] = #9)) do
    Start := Start + 1;
  Value := Copy(Rest, Start, Length(Rest));
  P := Pos(',', Value);
  if P > 0 then Value := Copy(Value, 1, P - 1);
  Value := Trim(Value);
  Result := Value;
end;

// The mod loader's registry, read the way the loader writes it: its JSON puts one key on a line,
// so a scan of the lines finds each mod, its version and whether it is switched on. This reads
// what the loader wrote rather than parsing JSON: a registry written on a single line names
// nothing here, and the dlls in the plugin folder are the witness then, as they always were. An
// empty answer is normal - a loader put in place before the loader repo existed has no registry.
// ExcludeOwn drops this mod's own record, which is what leaves the other mods a person is shown.
function LoaderRegistryModsIn(const LoaderRoot: string; const ExcludeId: string): string;
var
  Lines: TArrayOfString;
  I, Count: Integer;
  Line, Id, Name, Ver, Off, List: string;
begin
  Result := '';
  List := '';
  Count := 0;
  Id := '';
  if not LoadStringsFromFile(AddBackslash(LoaderRoot) + LoaderRegistryName, Lines) then Exit;
  for I := 0 to GetArrayLength(Lines) - 1 do begin
    Line := Lines[I];
    if Pos('"id":', Line) > 0 then begin
      if (Id <> '') and (CompareText(Id, ExcludeId) <> 0) then begin
        if Name = '' then Name := Id;
        List := List + Name;
        if Ver <> '' then List := List + ' v' + Ver;
        if Off = 'true' then List := List + ' (switched off)'
          else List := List + ' (enabled)';
        if Count > 0 then List := List + ', ';
        Count := Count + 1;
      end;
      Id := QuotedValueAfter(Line, 'id');
      Name := '';
      Ver := '';
      Off := '';
      Continue;
    end;
    if Pos('"name":', Line) > 0 then Name := QuotedValueAfter(Line, 'name')
    else if Pos('"version":', Line) > 0 then Ver := QuotedValueAfter(Line, 'version')
    else if Pos('"enabled":', Line) > 0 then Off := BareValueAfter(Line, 'enabled');
  end;
  if (Id <> '') and (CompareText(Id, ExcludeId) <> 0) then begin
    if Name = '' then Name := Id;
    List := List + Name;
    if Ver <> '' then List := List + ' v' + Ver;
    if Off = 'true' then List := List + ' (switched off)'
      else List := List + ' (enabled)';
    if Count > 0 then List := List + ', ';
  end;
  Result := List;
end;

// Every mod the loader records at this root, this mod's own record included.
function LoaderRegistryMods(const LoaderRoot: string): string;
begin
  Result := LoaderRegistryModsIn(LoaderRoot, '');
end;

// The other mods on this loader - which is the answer that decides whether the loader's folders
// may be swept at uninstall, and the two names a person is shown.
function OtherLoaderMods(const LoaderRoot: string): string;
begin
  Result := LoaderRegistryModsIn(LoaderRoot, 'techdiscmod');
end;

// The plugin dlls in this install's BepInEx\plugins that are not this mod's, named the way a
// person would name them: 'CustomCourseLoader\CustomCourseLoader.dll', or a loose 'Other.dll'.
function OtherPluginDllNames(const PluginsDir: string): string;
var
  Names: string;
  P: Integer;
begin
  Result := '';
  Names := '';
  if not DirExists(PluginsDir) then Exit;
  PluginDllNamesIn(PluginsDir, PluginsDir, Names, 2);
  P := Length(Names);
  if P >= 2 then
    Names := Copy(Names, 1, P - 2);
  Result := Names;
end;

// The game this install wired, read back from the record file the install wrote. Only the
// uninstall needs it: at that point the wizard is long gone and GameDirValue is empty.
function UninstallGameFolder: string;
begin
  Result := RecordedGame;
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

function ModHomeProblem(const Dir: string): string;
var
  Folder: string;
begin
  Result := '';
  if Dir = '' then begin
    Result := 'No folder was chosen.';
    Exit;
  end;
  if Pos(':', Dir) = 0 then begin
    Result := Dir + #13#10#10 + 'is not a folder on a drive. Give a full folder name, e.g.' +
      ' ' + '{#ModHomeDefault}' + ', or click Browse and pick one.';
    Exit;
  end;
  Folder := RemoveBackslashUnlessRoot(Dir);
  if (Length(Folder) = 2) and (Folder[2] = ':') then begin
    Result := Folder + #13#10#10 + 'is a whole drive. The mod goes in a folder of its own, e.g.' +
      ' ' + '{#ModHomeDefault}' + '.';
    Exit;
  end;
end;

function CommandLineValue(const Name: string): string;
var
  I: Integer;
  Param: string;
begin
  Result := '';
  for I := 1 to ParamCount() do begin
    Param := ParamStr(I);
    if CompareText(Copy(Param, 1, Length(Name) + 1), Name + '=') = 0 then begin
      Result := Copy(Param, Length(Name) + 2, Length(Param));
      Break;
    end;
  end;
end;

function InitializeSetup: Boolean;
var
  Problem: string;
  Chosen: string;
begin
  DetectedDir := DetectedGameDir;
  GameDirValue := DetectedDir;
  RecordedGame := '';
  Result := True;

  // /GameDir=<folder> names the game to wire. A silent run has no page to ask on, and this
  // repo's own test runs use it against a copy of the install rather than the real one.
  Chosen := CommandLineValue('/GameDir');
  if Chosen <> '' then begin
    Problem := GameDirProblem(Chosen);
    if Problem <> '' then begin
      Log(Problem);
      // A silent run waits on a MsgBox the way an interactive one does, so the words go to
      // the log and Setup stops without opening a window nobody is watching.
      if not WizardSilent() then MsgBox(Problem, mbError, MB_OK);
      Result := False;
      Exit;
    end;
    GameDirValue := Chosen;
  end else if WizardSilent() and (GameDirValue = '') then begin
    // Nothing found and nobody to ask: say so in the log and stop, rather than reaching
    // PrepareToInstall, whose error message a silent run would sit and wait on.
    Log('No Disc Golf Masters install was found through Steam on this machine, and no'
      + ' /GameDir=<folder> was given. ' + GameExeName + ' and ' + Il2CppDllName +
      ' must be in the folder named, or start the game once so Steam records it.');
    Result := False;
    Exit;
  end;
end;

procedure InitializeWizard;
begin
  GamePage := CreateInputDirPage(wpSelectDir,
    'Which Disc Golf Masters does this mod load into?',
    'The mod''s files go in the folder chosen on the previous page; the game is given two files' +
    ' that point at them, and this page says which game gets them.',
    'Choose the install to load into - the folder holding ' + GameExeName + ' and ' +
    Il2CppDllName + '.',
    False, '');
  GamePage.Add('Disc Golf Masters install folder');
  // what InitializeSetup settled: what Steam recorded, or the /GameDir= a scripted run gave
  GamePage.Values[0] := GameDirValue;

  if DetectedDir <> '' then begin
    WizardForm.InfoBeforeMemo.Lines.Add('');
    WizardForm.InfoBeforeMemo.Lines.Add('Found the game at: ' + DetectedDir);
    WizardForm.InfoBeforeMemo.Lines.Add('The mod''s files go to: ' + '{#ModHomeDefault}' +
      ' - the next page lets you change it, and the page after that confirms the game.');
  end else begin
    WizardForm.InfoBeforeMemo.Lines.Add('');
    WizardForm.InfoBeforeMemo.Lines.Add('No Disc Golf Masters install was found through Steam on' +
      ' this machine. Choose its folder on the page after the mod''s folder - the one holding' +
      ' ' + GameExeName + '.');
  end;
end;

function NextClick(CurPageID: Integer): Boolean;
var
  Problem: string;
begin
  Result := True;
  if CurPageID = wpSelectDir then begin
    Problem := ModHomeProblem(WizardDirValue);
    if Problem <> '' then begin
      MsgBox(Problem, mbError, MB_OK);
      Result := False;
      Exit;
    end;
  end;
  if CurPageID = GamePage.ID then begin
    Problem := GameDirProblem(RemoveBackslashUnlessRoot(GamePage.Values[0]));
    if Problem <> '' then begin
      MsgBox(Problem, mbError, MB_OK);
      Result := False;
      Exit;
    end;
    GameDirValue := RemoveBackslashUnlessRoot(GamePage.Values[0]);
  end;
end;

// The wizard checks each page as it is left; this is the check a silent run cannot skip.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if GameDirValue = '' then
    Result := 'No Disc Golf Masters install was found through Steam on this machine, and no' +
      ' game folder was given. Run this setup again and choose the folder holding' +
      ' ' + GameExeName + ' and ' + Il2CppDllName + ', or start the game once so Steam' +
      ' records it, or pass /GameDir=<folder>.'
  else
    Result := GameDirProblem(RemoveBackslashUnlessRoot(GameDirValue));
end;

function ReadRecordedGameDir: string;
var
  Lines: TArrayOfString;
  I: Integer;
  Line: string;
begin
  Result := '';
  if LoadStringsFromFile(AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\' + GameRecordName,
      Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Line := Trim(Lines[I]);
      if Line <> '' then begin
        Result := Line;
        Break;
      end;
    end;
end;

// Is the game up? A running game maps the loader it picked up from its own folder, so
// winhttp.dll - and every file in the mod's BepInEx - cannot be deleted while it runs. Inno
// skips a file it cannot delete and carries on, which leaves the game folder holding a loader
// whose uninstall log is gone: nothing left to go back for it. So the uninstall says "close the
// game" instead of half-doing the job.
//
// The script has no process API, so the answer comes from tasklist piped to findstr and read as
// that pipeline's exit code: findstr exits 0 when the game's line is in the list and 1 when it
// is not. A probe that cannot run answers "not running", which lets an uninstall through rather
// than blocking it over a failed check.
function GameProcessRunning: Boolean;
var
  ResultCode: Integer;
  Params: string;
begin
  Result := False;
  Params := '/C tasklist /NH /FI "IMAGENAME eq ' + GameExeName +
            '" | findstr /I /C:"' + GameExeName + '" > NUL';
  if not Exec('cmd.exe', Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then Exit;
  Result := ResultCode = 0;
end;

// Whether this uninstall was started quietly. WizardSilent is an install-time question: asked
// during an uninstall it raises 'Cannot call WizardSilent function during Uninstall', which Inno
// reports as a fatal internal error and the uninstall does nothing at all - so a refusal that was
// meant to be explained in words left the person with an internal error instead. The uninstall's
// own command line is what says it is quiet; the second phase carries the switch, as the log line
// 'Uninstall command line:' shows.
function UninstallIsQuiet: Boolean;
var
  I: Integer;
  Param: string;
begin
  Result := False;
  for I := 1 to ParamCount() do begin
    Param := ParamStr(I);
    if (CompareText(Copy(Param, 1, 11), '/VERYSILENT') = 0) or
       (CompareText(Copy(Param, 1, 7), '/SILENT') = 0) then begin
      Result := True;
      Break;
    end;
  end;
end;

function InitializeUninstall: Boolean;
begin
  RecordedGame := ReadRecordedGameDir;
  Result := True;
  if GameProcessRunning then begin
    Log('Uninstall refused: ' + GameExeName + ' is running and holds the loader files. '
      + 'Close the game and run Uninstall again.');
    if not UninstallIsQuiet then
      MsgBox('Disc Golf Masters is running, and a running game holds the files this uninstall '
        + 'has to delete - the loader in the game folder (winhttp.dll) above all.'
        + #13#10#10
        + 'Close the game and run Uninstall again. Nothing has been removed.',
        mbError, MB_OK);
    Result := False;
    Exit;
  end;
end;

// A path as this setup would write it, for comparison: one separator style, no trailing separator,
// and a relative path read as the game folder's own. Windows paths are not case-sensitive, so the
// comparison is made in one spelling.
function ComparablePath(const Path: string): string;
var
  Text: string;
begin
  // Inno's StringChange edits the string it is handed rather than returning one, and it takes that
  // string as a variable, so the constant parameter is copied first.
  Text := Path;
  StringChange(Text, '/', '\');
  Text := RemoveBackslashUnlessRoot(Text);
  Result := Uppercase(Text);
end;

// Whether an ini opens with a marker this repo knows. A comment that merely mentions it later in a
// line is not the marker: the marker is what opens the file's first line.
function IniHasMarker(const Ini: string; const Marker: string): Boolean;
var
  Lines: TArrayOfString;
  I: Integer;
begin
  Result := False;
  if not LoadStringsFromFile(Ini, Lines) then Exit;
  for I := 0 to GetArrayLength(Lines) - 1 do
    if Pos(Marker, Trim(Lines[I])) = 1 then begin
      Result := True;
      Exit;
    end;
end;

// Whether the game's startup file is already the mod loader's own, pointing at this folder. The loader
// owns that file: whoever brought the loader in wrote its header, and a second mod that rewrote it
// would claim it brought the loader in when another mod did, while the loader's registry says
// otherwise. An ini that carries the loader's marker, both switches the loader needs, and this
// folder's two paths is left exactly as it stands; the loader itself rewrites it when a path moves.
function GameIniAlreadyTheLoaderOwns(const ModHome: string): Boolean;
var
  Ini, Core, CoreClr: string;
begin
  Result := False;
  Ini := AddBackslash(GameDirValue) + 'doorstop_config.ini';
  if not FileExists(Ini) then Exit;
  if not IniHasMarker(Ini, LoaderMarker) then Exit;
  if IniValue(Ini, 'enabled') <> 'true' then Exit;
  if IniValue(Ini, 'ignore_disable_switch') <> 'true' then Exit;
  Core := IniValue(Ini, 'target_assembly');
  CoreClr := IniValue(Ini, 'coreclr_path');
  if (Core = '') or (CoreClr = '') then Exit;
  // A path written beside the ini is the game folder's own unless it is rooted; this setup always
  // writes rooted paths, so both spellings are compared after the game folder is folded in.
  if (Length(Core) < 2) or ((Core[2] <> ':') and (Core[1] <> '\')) then
    Core := GameDirValue + '\' + Core;
  if (Length(CoreClr) < 2) or ((CoreClr[2] <> ':') and (CoreClr[1] <> '\')) then
    CoreClr := GameDirValue + '\' + CoreClr;
  if ComparablePath(Core) <> ComparablePath(AddBackslash(ModHome) + 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') then Exit;
  if ComparablePath(CoreClr) <> ComparablePath(AddBackslash(ModHome) + 'dotnet\coreclr.dll') then Exit;
  Result := True;
end;

procedure WriteDoorstopIni;
var
  ModHome, Game, LineEnding, Text, Note: string;
  Lines: TArrayOfString;
begin
  ModHome := AddBackslash(ExpandConstant('{app}'));
  Game := AddBackslash(GameDirValue);

  // The loader's own startup file, already pointing here: left alone. The loader writes it, and a mod
  // that rewrote it would put its own header on a loader another mod brought in.
  if GameIniAlreadyTheLoaderOwns(ModHome) then begin
    Game := AddBackslash(GameDirValue) + 'doorstop_config.ini';
    if not IniHasMarker(Game, DoorstopMarker) then begin
      // This mod's marker is added as a comment, and nothing else is touched: this mod's own Uninstall,
      // its panel and tools read that line to know the install is theirs, and a file the loader wrote
      // carries only the loader's marker. The settings lines are left exactly as the loader wrote them.
      if LoadStringsFromFile(Game, Lines) then begin
        SetArrayLength(Lines, GetArrayLength(Lines) + 1);
        Lines[GetArrayLength(Lines) - 1] := '# this mod''s own marker, kept so its own tools read this' +
          ' install as theirs: ' + DoorstopMarker + ' (written by TechDiscMod-Setup {#AppVersion})';
        if not SaveStringsToFile(Game, Lines, False) then
          Log('Could not add this mod''s marker line to ' + Game +
              '; its own Uninstall will ask the mod loader instead.');
      end;
    end;
    if IniHasMarker(Game, DoorstopMarker) then
      Note := 'this mod''s marker is already in it.'
    else
      Note := 'this mod''s marker is added to it as a comment, which is what its own Uninstall reads.';
    Log('The game folder''s doorstop config is already the mod loader''s own file, pointing at ' +
        RemoveBackslashUnlessRoot(ModHome) + ': it carries the loader''s marker, enabled = true and ' +
        'ignore_disable_switch = true. Its settings are left as the loader wrote them; this setup writes' +
        ' no startup file, and ' + Note);
    if not SaveStringToFile(ModHome + 'TechDiscMod\' + GameRecordName, GameDirValue + #13#10, False) then
      Log('Could not write the record of the game folder in ' + ModHome + 'TechDiscMod');
    Exit;
  end;
  LineEnding := #13#10;
  // The loader is picked up from the game folder; these two paths are how it finds the rest of
  // the mod, which lives in the mod's own folder. Resolve-DgmDeployDir in tools\dgm-paths.ps1
  // reads this same line back to say where BepInEx and the plugin are.
  //
  // ignore_disable_switch is true so a stray DOORSTOP_DISABLE cannot switch the mod off: Steam
  // inherits that variable when it is restarted from inside a modded game and then hands it to
  // every game it launches, and the loader would load, say nothing and install no plugin. The
  // 'enabled' line below and the two files in the game folder are the only switches.
  Text := LoaderMarker + ' (written by TechDiscMod-Setup {#AppVersion}, which brings the mod loader in)' + LineEnding +
    '# this mod''s own marker, kept so its own tools read this install as theirs: ' + DoorstopMarker +
    ' (written by TechDiscMod-Setup {#AppVersion})' + LineEnding +
    '[General]' + LineEnding +
    'enabled = true' + LineEnding +
    'target_assembly=' + ModHome + 'BepInEx\core\BepInEx.Unity.IL2CPP.dll' + LineEnding +
    'redirect_output_log = false' + LineEnding +
    'boot_config_override =' + LineEnding +
    'ignore_disable_switch = true' + LineEnding +
    LineEnding +
    '[UnityMono]' + LineEnding +
    'dll_search_path_override =' + LineEnding +
    'debug_enabled = false' + LineEnding +
    'debug_address = 127.0.0.1:10000' + LineEnding +
    'debug_suspend = false' + LineEnding +
    LineEnding +
    '[Il2Cpp]' + LineEnding +
    'coreclr_path=' + ModHome + 'dotnet\coreclr.dll' + LineEnding +
    'corlib_dir=' + ModHome + 'dotnet' + LineEnding;
  if not SaveStringToFile(Game + 'doorstop_config.ini', Text, False) then
    MsgBox('Could not write ' + Game + 'doorstop_config.ini' +
      '. The mod will not load until that file is there.', mbError, MB_OK);

  // Which game this install wired, so the panel and mod.cmd can answer it without Steam's
  // records. A missing record costs only that fallback, so it is logged rather than raised.
  if not SaveStringToFile(ModHome + 'TechDiscMod\' + GameRecordName, GameDirValue + LineEnding, False) then
    Log('Could not write the record of the game folder in ' + ModHome + 'TechDiscMod');
end;

function LoaderRecordArgs(Param: string): string;
var
  Game, GuiExe, LoaderCli, Group, Desktop: string;
begin
  // This setup knows which game it wired, so it says so: tools\loader.ps1 can find an install
  // through Steam's records when nothing names one, and a setup program installing into a scratch
  // folder would otherwise record - and re-wire - the game the machine happens to have rather than
  // the one this install was pointed at. The mod folder is named too, because the ini this setup
  // just wrote is what the loader would otherwise read, and naming the folder says it plainly.
  Game := GameDirValue;
  Result := 'install -GameDir "' + RemoveBackslashUnlessRoot(Game) + '"';
  if SharedLoaderRoot <> '' then begin
    // Onto the loader the game already answers with. The plugin is named because it is not in that
    // loader's plugin folder yet - it is in this folder's payload, beside the panel - and nothing
    // else says which dll this install is. The loader's files are not handed over: that loader is
    // already a loader, so the loader's install copies this mod's plugin and nothing else.
    Result := Result + ' -DeployDir "' + SharedLoaderRoot + '"' +
              ' -Dll "' + AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\payload\' + PluginDllName + '"' +
              ' -Config "' + AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\payload\' + ConfigFileName + '"';
  end else begin
    Result := Result + ' -DeployDir "' + RemoveBackslashUnlessRoot(ExpandConstant('{app}')) + '"';
  end;
  // The loader's manager and its command line, from the payload this setup carried. The loader
  // copies both into its own folder and writes the shortcut to the copy, so deleting this mod's
  // folder later cannot take the window away from the mod that stays. Whoever installs first brings
  // the loader, so whoever installs first also gives the player the manager: no separate loader
  // install, and no second setup to run.
  GuiExe := ExpandConstant('{app}\TechDiscMod\vendor\mod-loader\DiscGolfMastersModManager.exe');
  LoaderCli := ExpandConstant('{app}\TechDiscMod\vendor\mod-loader\loader-cli.ps1');
  if FileExists(GuiExe) then
    Result := Result + ' -Gui "' + GuiExe + '"';
  if FileExists(LoaderCli) then
    Result := Result + ' -Cli "' + LoaderCli + '"';
  // This mod's own panel and this setup's own file, recorded on the loader. The manager opens the
  // panel by running it - it holds nothing of this mod, which is why the panel stays this mod's
  // program with its own settings in it - and it names this setup when this mod's copy under the
  // loader is gone, because a mod uninstalled from a manager has no folder left to install from.
  Result := Result + ' -ControlPanel "' + ExpandConstant('{app}\TechDiscMod\TechDiscModGui.exe') + '"';
  Result := Result + ' -Setup "' + ExpandConstant('{srcexe}') + '"';
  // Where the manager's shortcut goes: this setup's Start Menu group, and the Desktop always.
  // The manager is the point of entry to the mods, so its Desktop copy is not the desktopicon
  // box's to choose - that box is the control panel's Desktop shortcut alone, and a silent
  // install or a cleared /TASKS list leaves the Desktop with no way into the mods when the
  // manager's copy hangs on it. Two folders, joined for one parameter - loader.cmd hands the
  // list through cmd.exe as one string, and tools\loader.ps1 splits it back.
  Group := LoaderShortcutDir;
  Desktop := RemoveBackslashUnlessRoot(ExpandConstant('{autodesktop}'));
  if Group <> '' then begin
    if Desktop <> '' then
      Result := Result + ' -ShortcutDir "' + Group + ';' + Desktop + '"'
    else
      Result := Result + ' -ShortcutDir "' + Group + '"';
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Mods, ConfigTo, LineEnding: string;
begin
  // Asked before a file is copied: the answer decides whether this setup lays a loader down at all.
  // A game that already answers with another mod's loader keeps that loader, and this mod goes onto
  // it as a plugin - the second mod's install is not a second loader.
  if CurStep = ssInstall then begin
    SharedLoaderRoot := SharedLoaderForInstall;
    if SharedLoaderRoot <> '' then begin
      Log('This game already loads a mod loader from ' + SharedLoaderRoot + ', which this setup did not write.');
      Log('The loader''s own files - BepInEx, the .NET coreclr, the shim in the game folder - are left to that loader;' +
        ' this setup installs the Tech Disc mod''s plugin onto it and writes no doorstop config of its own.');
    end;
    Exit;
  end;

  // Installed means loaded: the loader's switch is written true and nothing else.
  if CurStep = ssPostInstall then begin
    LineEnding := #13#10;
    if SharedLoaderRoot <> '' then begin
      // Which loader this install put its plugin on, so the uninstall can ask that loader to take
      // it back off. The game's ini is not touched: it is that loader's own file, and it already
      // starts the loader this plugin loads through.
      if not SaveStringToFile(AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\' +
          LoaderHomeRecordName, SharedLoaderRoot + LineEnding, False) then
        Log('Could not record the loader this install installed onto: ' + SharedLoaderRoot);
      WriteGameRecord;
      // The config went beside that loader from the loader's own install, not from this setup's file
      // list: what a setup program copies is written into its uninstall log, and this mod's config is
      // one of the files its uninstall keeps - the play token in it belongs to the person who pasted it,
      // and a reinstall should come back to it. What is said here is only where that left it.
      ConfigTo := AddBackslash(SharedLoaderRoot) + 'BepInEx\config\' + ConfigFileName;
      if FileExists(ConfigTo) then
        Log('This mod''s config sits beside the loader it installed onto: ' + ConfigTo + '.')
      else
        Log('No config was placed at ' + ConfigTo + '; the plugin writes its own defaults at the next launch.');
      Mods := LoaderRegistryMods(SharedLoaderRoot);
      if Mods <> '' then
        Log('That loader records: ' + Mods + '. Each mod keeps its own files, and its own setup is what uninstalls it.');
    end else begin
      WriteDoorstopIni;
      // What the loader already records, named. Course Studio installs into this loader when this
      // mod brought it in first, and a person who installs the second mod should see both names -
      // the same two names the panel shows and the same two the loader's status prints.
      Mods := LoaderRegistryMods(ExpandConstant('{app}'));
      if Mods <> '' then begin
        Log('The mod loader at ' + ExpandConstant('{app}') + ' already records: ' + Mods + '.');
        Log('This setup installs only the Tech Disc mod''s own plugin; that mod keeps its own files, and ' +
          'its own setup is what uninstalls it.');
      end;
    end;
  end;
end;

// Whether the mod's folder is a folder of its own rather than the game folder. The record of the
// game this install wired answers that at uninstall time, when the wizard - and GameDirValue -
// are long gone; no record answers no, which leaves a folder in place rather than deletes a game
// folder on a guess.
function UninstallModHomeIsOwn: Boolean;
var
  Game: string;
begin
  Game := UninstallGameFolder;
  Result := (Game <> '') and
    (CompareText(RemoveBackslashUnlessRoot(Game), UninstallModHome()) <> 0);
end;

// The last sentence of the shared-loader message, which is a different thing depending on what the
// folder left standing is. A mod folder of its own can be deleted, and that takes the other mod's
// files with it; a mod installed inside the game folder cannot be spoken of that way - deleting it
// would be deleting the game - so the other mod is pointed at its own Uninstall instead.
function UninstallLeftFolderWords: string;
begin
  if UninstallModHomeIsOwn then
    Result := #13#10#10 + 'Deleting ' + UninstallModHome() + ' takes that mod''s plugin, its'
      + ' courses and its maps out too.'
  else
    Result := #13#10#10 + 'Those files sit inside the game folder this install was wired to, which'
      + ' is not a folder to delete: take that mod out with its own Uninstall.';
end;

// Ask the loader this mod was installed onto to take it back off. The plugin dll it copied there is
// not in this setup's install log, and the record naming it is the loader's, so this is the only way
// the dll and the record go together - and the loader itself decides to stay, because the mod that
// brought it is still on it.
procedure TakePluginOffLoader(const LoaderHome: string);
var
  Params, Game, LogFile, LoaderScript, Line: string;
  Lines: TArrayOfString;
  I: Integer;
  ResultCode: Integer;
begin
  Game := UninstallGameFolder();
  if Game = '' then begin
    Log('This uninstall cannot say which game the mod was wired to, so it does not ask the loader at ' +
      LoaderHome + ' to take it off: the plugin dll and its record there are left for that mod''s own tools.');
    Exit;
  end;
  LoaderScript := AddBackslash(ExpandConstant('{app}')) + 'TechDiscMod\tools\loader.ps1';
  if not FileExists(LoaderScript) then begin
    Log('There is no ' + LoaderScript + ' to ask the loader at ' + LoaderHome + ' to take this mod off it.'
      + ' Its record and its copy of the plugin dll stay there; remove them with that mod''s loader tools.');
    Exit;
  end;
  if (Pos('''', Game) > 0) or (Pos('''', LoaderHome) > 0) or (Pos('''', LoaderScript) > 0) then begin
    // An apostrophe cannot be quoted into a PowerShell command line. Uninstalling anyway would leave the
    // plugin and the record behind in silence, so the words say what to run instead.
    Log('A recorded path holds an apostrophe, which cannot be passed to the loader here. Run ' +
      LoaderScript + ' -Verb uninstall -Mod techdiscmod -GameDir "' + Game + '" -DeployDir "' +
      LoaderHome + '" yourself.');
    Exit;
  end;
  // PowerShell runs the loader's own script and writes what it said to a file this uninstall reads back
  // into its log. cmd.exe cannot be asked for the same in one line: a quoted path inside a /C string
  // loses its closing quote to cmd's own quote-stripping rule, and cmd answers 'syntax is incorrect'
  // without running anything - which is how a plugin dll came to be left on the other mod's loader.
  // `*>&1` is every stream, not just the error one: the loader says what it did with the plain words of
  // a script, and those words are the record of an uninstall that left something behind.
  LogFile := AddBackslash(GetTempDir) + 'techdisc-loader-uninstall.log';
  Params := '-NoProfile -ExecutionPolicy Bypass -Command "& ''' + LoaderScript +
            ''' -Verb uninstall -Mod techdiscmod -GameDir ''' + Game + ''' -DeployDir ''' +
            LoaderHome + ''' *>&1 | Out-File -Encoding ascii ''' + LogFile + '''; exit $LASTEXITCODE"';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), Params, '',
      SW_HIDE, ewWaitUntilTerminated, ResultCode) then begin
    Log('Could not ask the mod loader at ' + LoaderHome + ' to take this mod off it. Its record and its'
      + ' copy of the plugin dll stay there; remove them with that mod''s loader tools.');
    Exit;
  end;
  if LoadStringsFromFile(LogFile, Lines) then begin
    for I := 0 to GetArrayLength(Lines) - 1 do begin
      Line := Trim(Lines[I]);
      if Line <> '' then
        Log('  the loader said: ' + Line);
    end;
    DeleteFile(LogFile);
  end;
  if ResultCode <> 0 then
    Log('The mod loader did not finish taking this mod off ' + LoaderHome + ' (exit code ' +
      IntToStr(ResultCode) + '). Its plugin dll and its record may still be there; ' +
      LoaderScript + ' -Verb uninstall says what is left.')
  else
    Log('The mod loader took this mod off ' + LoaderHome + ': its plugin dll and its record are gone,'
      + ' its config is left beside that loader, and that loader stays for the mod that brought it.');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Lines: TArrayOfString;
  I: Integer;
  Game, Ini, Shim, ModHome, LoaderHome: string;
  LoaderIsOther: Boolean;
  IsOurs: Boolean;
  OtherWords: string;
begin
  // Asked before anything is deleted: once the loader's folders are gone the question cannot be
  // asked at all, and its answer is what decides which folders may be swept.
  if CurUninstallStep = usUninstall then begin
    LoaderHome := UninstallLoaderHome();
    SharedLoaderDlls := OtherPluginDllNames(AddBackslash(LoaderHome) + 'BepInEx\plugins');
    // The loader's registry is read beside the dlls, because the two answers are not the same
    // question: a mod switched off has its dll renamed as 'X.dll.disabled', which the dll scan
    // does not see, and its courses and imported maps are still sitting in that folder with a
    // claim on them. Either answer alone is enough to leave the loader's folders standing.
    SharedLoaderMods := OtherLoaderMods(LoaderHome);
    if SharedLoaderDlls <> '' then
      Log('Another mod''s plugin loads through this loader: ' + SharedLoaderDlls + '. Those files'
        + ' were not written by this setup, so the loader''s folders are left where they are at the'
        + ' end of this uninstall; only the files this setup put down go.');
    if SharedLoaderMods <> '' then
      Log('The mod loader records another mod on this loader: ' + SharedLoaderMods + '. Its own setup '
        + 'installs and uninstalls it; this uninstall leaves its files, its plugin and its data alone.');
    // This mod went onto somebody else's loader: ask that loader to take it back off, before this
    // uninstall forgets where it put it.
    if CompareText(LoaderHome, UninstallModHome()) <> 0 then
      TakePluginOffLoader(LoaderHome);
    Exit;
  end;

  // After the deletions, not before them: whether the loader went is only known once Inno has
  // tried, and that answer decides what may be done with the ini.
  if CurUninstallStep <> usPostUninstall then Exit;

  // What this setup created around the plugin. With nothing else loading through this loader the
  // folders are swept whole, because a launched game writes interop assemblies, a type cache and
  // past-launch logs into BepInEx and none of that is in the install log; leaving them would
  // leave a mod folder nobody owns. With another mod's plugin in the plugin folder nothing is
  // swept: that folder is that mod's home as much as this one's - its plugin, its courses and its
  // imported maps are in it - and this uninstall has no claim on any of it.
  ModHome := UninstallModHome();
  LoaderHome := UninstallLoaderHome();
  LoaderIsOther := CompareText(LoaderHome, ModHome) <> 0;

  if LoaderIsOther then begin
    // The loader this mod loaded through is another mod's, and it stays: its BepInEx, its coreclr,
    // its manager and that manager's shortcut belong to the mod that brought it. This mod's own
    // folder is its own to take away, and its plugin and record went by the loader's own uninstall.
    Log('Left in place: ' + LoaderHome + ' - the loader this mod loaded through. Another mod brought'
      + ' it, that mod''s setup installs and uninstalls it, and its files, its manager and its shortcut'
      + ' are not this uninstall''s to touch.');
    if UninstallModHomeIsOwn and (not DelTree(ModHome, True, True, True)) and
       DirExists(ModHome) then
      Log('Could not remove ' + ModHome + '. Delete it yourself once nothing holds it.');
  end else if (SharedLoaderDlls <> '') or (SharedLoaderMods <> '') then begin
    Log('Left in place: ' + AddBackslash(ModHome) + 'BepInEx, because ' +
      SharedLoaderDlls + SharedLoaderMods + ' loads through this loader. What this setup installed there - the loader''s core and the'
      + ' plugin dll - is gone, so nothing starts that plugin until its own setup gives it a'
      + ' loader; its own files, its dll in its folder and the courses and maps beside it, are'
      + ' untouched, and ' + ModHome + ' is left standing around them.');
    if not UninstallIsQuiet then begin
      OtherWords := SharedLoaderDlls;
      if SharedLoaderMods <> '' then
        OtherWords := OtherWords + #13#10 + 'and the mod loader records ' + SharedLoaderMods;
      MsgBox('The Tech Disc mod is uninstalled: its plugin, its panel and the files this setup'
        + ' wrote are gone.'
        + #13#10#10 + 'The folder it installed into was left in place because another mod loads'
        + ' through this loader:' + #13#10 + OtherWords
        + #13#10#10 + 'Its own files stay in ' + AddBackslash(ModHome) + 'BepInEx\plugins' +
        ' - this uninstall does not touch a mod it did not install. That plugin loads nothing now,'
        + ' because the loader it loaded through is gone: run that mod''s own setup to give it a'
        + ' loader of its own, or its own installer onto a loader this mod leaves standing.'
        + UninstallLeftFolderWords,
        mbInformation, MB_OK);
    end;
  end else begin
    // A folder Inno already emptied is not a folder left behind, so the words are only said when
    // something is still standing in it.
    if (not DelTree(AddBackslash(ModHome) + 'BepInEx', True, True, True)) and
       DirExists(AddBackslash(ModHome) + 'BepInEx') then
      Log('Could not remove ' + AddBackslash(ModHome) + 'BepInEx. Delete it yourself once'
        + ' nothing holds it.');
    if (not DelTree(AddBackslash(ModHome) + 'dotnet', True, True, True)) and
       DirExists(AddBackslash(ModHome) + 'dotnet') then
      Log('Could not remove ' + AddBackslash(ModHome) + 'dotnet. Delete it yourself once'
        + ' nothing holds it.');
    // The loader's own folder: its library, its command line and its manager, written by the loader
    // rather than by this setup, so none of it is in the install log. Nothing loads through this
    // loader now, so it is a leftover; the folder is the loader's, and a folder of the loader's own
    // holds nothing of a player's.
    if (not DelTree(AddBackslash(ModHome) + 'loader', True, True, True)) and
       DirExists(AddBackslash(ModHome) + 'loader') then
      Log('Could not remove ' + AddBackslash(ModHome) + 'loader - the mod loader''s own library, '
        + 'command line and manager. Delete it yourself once nothing holds it.');
    // The manager's shortcut, where the loader wrote it. The registry names the same file, and
    // loader.cmd uninstall takes it out on its own; this is the Add/Remove Programs path, where the
    // loader's removal is not what ran.
    if not DeleteFile(AddBackslash(LoaderShortcutDir) + LoaderShortcutName) then
      Log('Could not remove the mod loader''s shortcut in ' + LoaderShortcutDir +
        '. It opens a manager that is gone; delete it yourself.');
    if not DeleteFile(AddBackslash(ExpandConstant('{autodesktop}')) + LoaderShortcutName) then
      Log('Could not remove the mod loader''s shortcut on the Desktop.');
    // The shortcut under the manager's earlier name, in the same two places. It opens a file that no
    // install writes any more, so it goes whether or not this setup ever wrote it.
    if not DeleteFile(AddBackslash(LoaderShortcutDir) + LegacyLoaderShortcutName) then
      Log('Could not remove the mod loader''s older shortcut in ' + LoaderShortcutDir + '.');
    if not DeleteFile(AddBackslash(ExpandConstant('{autodesktop}')) + LegacyLoaderShortcutName) then
      Log('Could not remove the mod loader''s older shortcut on the Desktop.');
    // The mod's own folder whole, when it is a folder of its own. A game folder is never deleted
    // by folder: its two files go by the install log, file by file.
    if UninstallModHomeIsOwn and (not DelTree(ModHome, True, True, True)) and
       DirExists(ModHome) then
      Log('Could not remove ' + ModHome + '. Delete it yourself once nothing holds it.');
  end;

  Game := UninstallGameFolder;
  if Game = '' then Exit;
  Ini := AddBackslash(Game) + 'doorstop_config.ini';
  Shim := AddBackslash(Game) + 'winhttp.dll';

  if LoaderIsOther then begin
    // Those two files are how the game finds the loader, and that loader stays for the mod that
    // brought it: taking them out would switch the other mod off at the game's own door.
    Log('The game folder keeps ' + Ini + ' and ' + Shim + ': they belong to the loader at ' +
      LoaderHome + ', which another mod still loads through.');
    Exit;
  end;

  IsOurs := False;
  if LoadStringsFromFile(Ini, Lines) then
    for I := 0 to GetArrayLength(Lines) - 1 do
      if Pos('TechDiscInput doorstop config', Lines[I]) > 0 then
      begin
        IsOurs := True;
        Break;
      end;
  if not IsOurs then Exit;

  // The loader is still there, so something held it and the uninstall could not finish. Leave
  // the ini beside it: that file is the record saying the loader belongs to this mod, which is
  // what lets tools\mod.cmd uninstall - or this uninstall run again - name it and take it out.
  // Deleting the ini here would leave a loader nobody could identify afterwards, which is how a
  // game folder came to be left with winhttp.dll and no way to finish.
  if FileExists(Shim) then begin
    Log('Uninstall did not finish: ' + Shim + ' could not be deleted, so ' + Ini +
      ' was left in place as the record that it is this mod''s. Close the game and delete that'
      + ' loader, or run TechDiscMod\tools\mod.cmd uninstall while that folder is still there.');
    if not UninstallIsQuiet then
      MsgBox('The loader could not be removed from the game folder:'
        + #13#10 + Shim
        + #13#10#10 + 'Something is holding it - almost always a running game. The rest of the mod'
        + ' has been taken out, but the mod is NOT fully uninstalled.'
        + #13#10#10 + 'The game''s doorstop_config.ini was left beside it on purpose: that file is'
        + ' the record saying the loader is this mod''s, so it can be named and removed later.'
        + ' Nothing loads from that pair: the ini points at the mod''s loader, and this uninstall'
        + ' has removed that.'
        + #13#10#10 + 'To finish: close the game and delete ' + Shim + #13#10 + 'and '
        + Ini + ' by hand, or run TechDiscMod\tools\mod.cmd uninstall while that folder is still'
        + ' there.',
        mbError, MB_OK);
    Exit;
  end;

  // Both files went: take the ini this setup wrote rather than copied, so it is not left pointing
  // at a loader that no longer exists. Only ever when it carries this mod's line - a config
  // someone else wrote stays exactly as it is.
  if not DeleteFile(Ini) then
    Log('Could not remove ' + Ini + ' - delete it yourself: it names a loader this'
      + ' uninstall has taken out.');
end;
