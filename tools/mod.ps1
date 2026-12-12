# mod.ps1 - put the TechDisc mod in the game, or take it out, in one command, without
# copying files by hand.
#
#   tools\mod.cmd status              what is installed where, and what the next launch does
#   tools\mod.cmd install             put the mod's two files in the game folder: installed
#                                     means it loads, and the Tech Disc throws the disc
#   tools\mod.cmd uninstall           delete those two files again (nothing else is deleted)
#   tools\mod.cmd play-normal         the plugin's config back to the app's own play: the
#                                     launch override off, the harness keys off, the disc flown
#                                     on the app's default engine - TechDiscWithWind, the Tech
#                                     Disc's computed path with the game's wind on it. What a
#                                     test run left in the file goes with it.
#
# There is no on and no off. An install is an install: the two files go in, doorstop_config.ini
# says `enabled = true`, and BepInEx loads from the next launch - so the Tech Disc is the throw
# source. Nothing in this repo writes anything but true into that line; an ini that says
# otherwise is a leftover from an older build, and re-running install puts it back. Taking the
# mod out is uninstall, which is the game exactly as shipped. There is no second switch
# either: no key in game and no config key hands the throw back to the game's own controls.
# What the plugin's config still decides is which numbers go onto which disc (Launch.Enabled
# and the Launch.* values, and the TechDisc keys), and LaunchOverride.Writes is the rule that
# says whether a throw is written at all: nothing armed - no Tech Disc throw and Launch.Enabled
# off - and the game's own swing throws. Which ENGINE flies a disc is a second rule, in
# FlightRule.cs: a disc thrown with the game's own controls, and a putt, fly the game's own
# physics engine unmodified, a Tech Disc throw flies whatever TechDisc.FlightEngine selects -
# the control panel's four radio options, of which TechDiscWithWind is the app's default - and a
# disc comes back to the game's engine at the first contact.
# TechDisc.AlwaysUseSelectedEngine is the box that overrides it, TechDisc.PuttingUsesSelectedEngine
# is the box that asks for the throw rather than for a game putt when a Tech Disc is thrown in the
# game's putting mode, TechDisc.ForceDisableWind is the
# box that takes the wind off whichever engine is selected, and Debug.TestFlightEngine is the key
# that says the session is measuring an engine rather than playing.
#
# What install changes in the game folder is one line's worth of text in
# doorstop_config.ini, so an install needs no rebuild, no Steam verify and no deploy folder
# present - and it survives a game update (re-run install after an update, then regenerate the
# proxies and rebuild the plugin).
#
# The two files it adds are winhttp.dll (Unity's doorstop shim) and doorstop_config.ini
# (which says where BepInEx lives). Everything else - BepInEx, the plugin dll, its config,
# its logs - stays in the deploy folder, so the game folder is only ever two files bigger
# and uninstall removes exactly those. For an install made by TechDiscMod-Setup.exe the
# deploy folder is the mod's own folder, C:\Games\DiscGolfMasters_TechDiscMod unless another
# was chosen, and that is read out of the ini rather than assumed, which is what makes these
# commands work on either layout.
#
# The mod is built for the shipped IL2CPP build (Steam app 2819400); an install without
# GameAssembly.dll is not that build and is refused.
#
# The .cmd wrappers in this folder run this script with -ExecutionPolicy Bypass, which is
# what a machine where "running scripts is disabled" needs.
#
#   powershell -File tools\mod.ps1 -Action install
#   powershell -File tools\mod.ps1 -Action install -GameDir "D:\SteamLibrary\steamapps\common\Disc Golf Masters"
#   powershell -File tools\mod.ps1 -Action install -Build
#
# `enable` and `disable` are still accepted, so an old note typed at a prompt does nothing
# surprising: enable installs - which is what turning it on used to mean - and disable says
# there is no off switch and points at uninstall.

param(
    [ValidateSet('status', 'install', 'uninstall', 'play-normal', 'enable', 'disable')]
    [string]$Action = 'status',
    [string]$GameDir = '',
    [string]$RepoDir = (Split-Path -Parent $PSScriptRoot),
    [string]$DeployDir = '',
    [switch]$Build
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# ---- where the game is ---------------------------------------------------------------

$GameDir = Find-DgmInstallDir -Chosen $GameDir
if (-not $GameDir) {
    throw "Could not find 'Disc Golf Masters.exe'. Pass -GameDir <folder containing the game>, or run the installer (tools\build-installer.ps1 makes TechDiscMod-Setup.exe)."
}
if (-not (Test-DgmIl2Cpp $GameDir)) {
    throw "$GameDir holds no GameAssembly.dll, so it is not the shipped IL2CPP build of Disc Golf Masters (Steam app 2819400) that this mod is built for."
}

if (-not $DeployDir) { $DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir }

$ini   = DgmPath $GameDir 'doorstop_config.ini'
$shim  = DgmPath $GameDir 'winhttp.dll'
$marker = $DgmDoorstopMarker
$plugin = DgmPath $DeployDir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'
$log    = DgmPath $DeployDir 'BepInEx\LogOutput.log'

# Read from the folder every time it is asked, not once at the top: install and uninstall change
# what is there, and status answers about the folder as it now stands. Get-DgmGameFolderState is
# the one place that decides whose the two game-folder files are, so status, uninstall and the
# panel cannot describe the same folder three different ways.
function Game-Folder-State { Get-DgmGameFolderState -GameDir $GameDir -DeployDir $DeployDir }

# The version the plugin dll carries, which is what the game logs at Awake: the build number and
# the commit the build was made from (tools\mod-version.psm1 works it out, the plugin project's
# StampModVersion target stamps it, and tools\build-installer.ps1 names the setup program for the
# same string). A dll built where git could not answer says so rather than reading as versionless.
function Plugin-Version([string]$Path) {
    if (-not (Test-Path $Path)) { return '' }
    $v = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($Path).ProductVersion
    # A dll with no version resource at all reads as 0.0.0.0 rather than as nothing, which is
    # every dll built before the version was stamped into the assembly.
    if (-not $v -or $v -eq '0.0.0.0') { return 'no version stamped (built before versions were stamped)' }
    return $v
}

function Is-Installed { (Game-Folder-State).Installed }

# The half-uninstalled state: the loader is still in the game folder and the ini that named it is
# gone, so nothing loads but the folder is not back to as shipped either. Say it as that, never as
# "uninstalled".
function Shim-Left-Behind { (Game-Folder-State).ShimLeftBehind }

# The line the two states share: what the game folder holds, and what finishes it.
function Game-Folder-Files-Note {
    $s = Game-Folder-State
    if ($s.ShimLeftBehind) {
        return "winhttp.dll is still in the game folder with no doorstop_config.ini beside it - an " +
               'uninstall that could not delete it (a running game holds the loader it loaded). ' +
               'Nothing loads at the next launch, but the folder is not back to as shipped: ' +
               'tools\mod.cmd uninstall takes that file out.'
    }
    if ($s.IniPresent -and $s.IniIsOurs -and (-not $s.ShimPresent)) {
        return "doorstop_config.ini is in the game folder and winhttp.dll is not, so nothing loads " +
               'at the next launch. tools\mod.cmd uninstall takes that file out too.'
    }
    if ($s.ShimClaim -eq 'ours-ini-only') {
        return "doorstop_config.ini of ours is in the game folder beside a winhttp.dll that is not a " +
               "loader - it reads as '$($s.ShimContent)', the game's own winhttp.dll that a Steam " +
               'verify or a game update put back. Nothing loads. tools\mod.cmd uninstall removes the ini ' +
               'of ours and leaves that file, which is the game''s.'
    }
    if ($s.ShimPresent -and $s.IniPresent -and (-not $s.IniIsOurs) -and (-not $s.IniIsLoader)) {
        return "a doorstop_config.ini that is not ours, and a winhttp.dll beside it, are in the game " +
               'folder - another mod framework''s files. This toolchain leaves both exactly as they are.'
    }
    if ($s.ShimPresent -and (-not $s.IniPresent) -and ($s.ShimClaim -eq 'unknown')) {
        return "a winhttp.dll is in the game folder that this toolchain cannot say is ours " +
               '(it reads as a doorstop loader, and no witness ties it to this mod). Nothing loads while ' +
               'no doorstop_config.ini names a loader, but the folder is not back to as shipped either: ' +
               'delete that file yourself, or run tools\uninstall-mod.ps1 -Force if you know it came ' +
               'from a Tech Disc install.'
    }
    return ''
}

function Enabled-State {
    if (-not (Test-Path $ini)) { return $null }
    $t = Get-Content $ini -Raw
    if ($t -match '(?m)^\s*enabled\s*=\s*(\w+)') { return $Matches[1].ToLower() }
    return $null
}

# The loader's own line, written `true` and never anything else: an installed mod loads. The
# replace exists because a doorstop_config.ini an older build wrote can hold `enabled = false`,
# and install is the command that puts it right.
function Set-Enabled([string]$on) {
    $t = Get-Content $ini -Raw
    $t = [regex]::Replace($t, '(?m)^(\s*enabled\s*=\s*)\w+', "`$1$on")
    Set-Content -Path $ini -Value $t -Encoding ASCII
}

# The plugin's own config, in the deploy folder. BepInEx writes it on the first launch and
# saves it when a value changes in game, so a missing file is normal and a file holding only
# the one key we want is enough - BepInEx fills in the rest with the plugin's defaults.
$pluginCfg = DgmPath $DeployDir 'BepInEx\config\com.techdisc.input.cfg'

# What the plugin's config holds for the launch override and the harness keys. BepInEx saves
# the file when something changes in game, so a test run can leave the override on, a drive's
# numbers in the value keys and the menu driver allowed - all three are play changes, and the
# person who only wants to play should be able to see and undo that in one line. Keys the
# plugin no longer reads are named too: they say nothing, and leaving them in the file makes
# it look like there is a switch behind them.
function Plugin-Config-Notes {
    if (-not (Test-Path $pluginCfg)) { return @() }
    $t = Get-Content $pluginCfg -Raw
    $notes = @()
    # What TechDisc.FlightEngine names, empty when the file holds no such key or names nothing.
    # Started empty rather than left unset, because the three legacy switches below are only
    # worth a line while this names nothing.
    $engine = ''
    if ($t -match '(?ms)\[TechDisc\].*?^\s*Enabled\s*=\s*(\w+)') {
        $notes += "TechDisc.Enabled = $($Matches[1]) is a key the plugin no longer reads: the Tech Disc is the throw source. tools\mod.cmd play-normal writes the file without it"
    }
    if ($t -match '(?ms)\[Debug\].*?^\s*LaunchOverrideInGameControls\s*=\s*(\w+)') {
        $notes += "Debug.LaunchOverrideInGameControls = $($Matches[1]) is a key the plugin no longer reads: there is no harness exception to the write rule"
    }
    # The flight selection: one key, four values, the panel's four radio options. Normal play
    # names TechDiscWithWind, the app's default, so anything else is a flight change worth saying
    # out loud - and an empty key is worth saying too, because then the engine is whatever a
    # legacy switch names, or the app's own default, which is not nothing.
    if ($t -match '(?ms)\[TechDisc\].*?^\s*FlightEngine[ \t]*=[ \t]*([^\r\n]*)') {
        $engine = $Matches[1].Trim()
        if ($engine -eq '') {
            $notes += 'TechDisc.FlightEngine names nothing, so the engine is whatever a switch an older build wrote names - TechDisc.SimulatedFlight, TechDisc.TunedFlight, TechDisc.SimulatedFlightWind - and where none of those is on it is the app''s default, TechDiscWithWind: the path the TechDisc servers computed for the throw, with the game''s own wind terms put on it. tools\mod.cmd play-normal writes the key as TechDiscWithWind'
        } elseif ($engine -eq 'TechDiscWithWind') {
            # Normal play, and the app's default engine. One line is still worth saying: this engine
            # holds the throw at the tee while the servers compute the path, and a session with no
            # play token flies the game's own engine instead, which is otherwise a silence.
            $notes += 'TechDisc.FlightEngine is TechDiscWithWind, the app''s default and what tools\mod.cmd play-normal writes: a Tech Disc throw holds at the release while the TechDisc servers compute its path - up to TechDisc.FlightWaitSec, 4 s - and flies that path with the game''s own two wind terms on it (WindPushForce, and the drag the changed airspeed adds), so a wind moves the disc off the still-air path the servers returned; the path''s ground is a flat plane below the release and the disc goes back to the game at the first touch of real ground or when the path runs out. With no play token there is no path and the game''s own engine throws that disc, said in the log. The wind''s lift half cannot be applied - the pose is written from the path every frame - while its moment half goes on the attitude through TechDisc.WindLeanFraction; TechDisc.WindStrength sets how hard the two velocity terms push together and is 0.5 by default, a stopgap rather than a fit, TechDisc.WindDragFraction and TechDisc.WindPushFraction set each half alone, and TechDisc.WindDragShape says which drag the along-line wind is read through - Shipped, a flat 1, or Fitted, WindResponse.cs''s curve, which stays off the default until the gate of plans\wind-refit-on-a-path.md is met. analysis\flight-comparison\wind-minoka\README.md says why the drag half is the one a run turns down'
        } elseif ($engine -eq 'BaseGameEngine') {
            $notes += 'TechDisc.FlightEngine is BaseGameEngine: the game''s own physics engine exactly as installed, which moves nothing and asks nothing of the TechDisc servers, so this hole''s wind and this hole''s terrain fly the disc. tools\mod.cmd play-normal writes the key as TechDiscWithWind, the app''s default engine, so this is a selection rather than the file''s own play'
        } elseif ($engine -eq 'SimpleTunedBaseGame') {
            $notes += 'TechDisc.FlightEngine is SimpleTunedBaseGame, an engine this build no longer offers - the option that put a gain fitted on the throw''s release speed on the disc and changed nothing else about the flight. It is read as no choice, so a legacy switch decides and the app''s default, TechDiscWithWind, decides where none is on, and the plugin rewrites the key as the engine it settled on'
        } elseif ($engine -eq 'TunedBaseGameEngine') {
            $notes += "TechDisc.FlightEngine is TunedBaseGameEngine: the game's own engine with the fitted numbers from tuned-flight.cfg on the disc's lift, drag, moment, angle of attack, spin bleed, transverse drag, inertia and turn/fade. Nothing is asked of TechDisc, and this hole's wind and terrain stay in the flight. Only a Tech Disc throw flies it; a disc comes back to unmodified numbers the moment it touches anything; dotnet run --project src\TechDiscPhysics -- fit writes the numbers"
        } elseif ($engine -eq 'TechDiscNoWind') {
            $notes += 'TechDisc.FlightEngine is TechDiscNoWind: a Tech Disc throw holds at release while the TechDisc servers compute its path and then flies that path, in still air - the flight request carries no wind field and the path''s ground is a flat plane below the release, not this hole''s terrain. The disc goes back to the game at the first touch of real ground or when the path runs out'
        } elseif ($engine -eq 'TechDiscWithWind') {
            $notes += 'TechDisc.FlightEngine is TechDiscWithWind: that same computed path with the game''s own two wind terms put on it (WindPushForce, and the drag the changed airspeed adds), so a wind moves the disc off the still-air path the servers returned. The wind''s lift and moment halves cannot be applied - the pose is written from the path every frame. TechDisc.WindStrength sets how hard the two push together and is 0.5 by default, half of them, a stopgap rather than a fit; TechDisc.WindDragFraction and TechDisc.WindPushFraction set each half alone, and TechDisc.WindDragShape says which drag the along-line wind is read through - Shipped, a flat 1, or Fitted, WindResponse.cs''s curve, which stays off the default until the gate of plans\wind-refit-on-a-path.md is met. analysis\flight-comparison\wind-minoka\README.md says why the drag half is the one a run turns down'
        } else {
            $notes += "TechDisc.FlightEngine is $engine, which names none of the four options the plugin and the panel list (BaseGameEngine, TunedBaseGameEngine, TechDiscNoWind, TechDiscWithWind): it is read as no choice, so a legacy switch decides and the app's default, TechDiscWithWind, decides where none is on"
        }
    }
    # The key that moves the selection in game. It is a control rather than a flight change, so it
    # is only worth a line when it names nothing, names a key this build already uses, or names a
    # key other than the default - the three states where pressing does not do what a person expects.
    if ($t -match '(?ms)\[Controls\].*?^\s*EngineKey[ \t]*=[ \t]*([^\r\n]*)') {
        $engineKey = $Matches[1].Trim()
        $taken = @('f9', 'f10', 'f12', 'z', 'x', 'backspace', 'uparrow', 'downarrow', 'leftarrow', 'rightarrow')
        $norm = ($engineKey -replace '[^A-Za-z0-9]', '').ToLower()
        if ($engineKey -eq '') {
            $notes += 'Controls.EngineKey names nothing, so no key changes the selected engine in game and the control panel''s four radios are the only way to choose one. tools\mod.cmd play-normal writes it as P: one press moves TechDisc.FlightEngine to the next of the four options and round again from the last to the first, writing the key each time so the choice is kept'
        } elseif ($taken -contains $norm) {
            $notes += "Controls.EngineKey is $engineKey, a key this build already uses - F9 swings or steps the pointer, F10 presses the UI driver and the launch-override line, F12 drives the menus and the game's debug UI, Z and X step the lie, Backspace walks back to it and the four arrows steer the aim - so the name is refused and no key moves the selection. Name another key (P, G, F7, Tab, PageUp) or empty for no cycle key at all"
        } elseif ($norm -match '^\d+$') {
            $notes += "Controls.EngineKey is $engineKey, a number rather than a key name, and the plugin refuses it: a key enum reads 1 as the key whose value happens to be 1, which is not the digit key anyone meant to write. Name the key the input system names it - Digit1 to Digit0 for the row of digits, Numpad0 to Numpad9 for the numpad, P, G, F7, Tab, PageUp for the rest - or leave it empty for no cycle key"
        } elseif ($norm -ne 'p') {
            $notes += "Controls.EngineKey is $engineKey rather than the default P: that key moves TechDisc.FlightEngine to the next of the four options on the tee, and round again from the last to the first, writing the key on every press so the pane's engine line, the next throw and the next launch all read the same choice"
        }
    }
    # The key that throws the last throw again. It swings a disc, so the refusals are wider than the
    # cycle key's: a name the shipped game binds would do something else on the same press. The three
    # states worth a line are the same three - nothing named, a name refused, a name that is not the
    # default - and the debug switch is a fourth, because off takes this key and F9, F10 and F12 out.
    if ($t -match '(?ms)\[Controls\].*?^\s*ReplayKey[ \t]*=[ \t]*([^\r\n]*)') {
        $replayKey = $Matches[1].Trim()
        $rnorm = ($replayKey -replace '[^A-Za-z0-9]', '').ToLower()
        $buildTaken = @('f9', 'f10', 'f12', 'z', 'x', 'backspace', 'uparrow', 'downarrow', 'leftarrow', 'rightarrow')
        $gameBound = @('space', 'shift', 'ctrl', 'e', 'f', 'c', 'r', 'w', 's', 'a', 'd', 'q', 'tab', 'escape', 'enter', 'pageup', 'pagedown', 'home', 'end', 'comma', 'period', '1', '2')
        # The two key entries cannot both hold one key: a press can carry only one action, and which
        # of the two the plugin refuses is the sibling entry's own name, read from the same file.
        $cycleName = ''
        if ($t -match '(?ms)\[Controls\].*?^\s*EngineKey[ \t]*=[ \t]*([^\r\n]*)') {
            $cycleName = ($Matches[1] -replace '[^A-Za-z0-9]', '').ToLower()
        }
        if ($replayKey -eq '') {
            $notes += 'Controls.ReplayKey names nothing, so no key throws the last throw again and the only way to throw one is the game''s own swing or a Tech Disc throw. tools\mod.cmd play-normal writes it as G: one press repeats the throw the last disc left with - its speed, spin, hyzer, nose, release angle above the aim and arm - on whichever engine TechDisc.FlightEngine holds at that moment'
        } elseif ($buildTaken -contains $rnorm) {
            $notes += "Controls.ReplayKey is $replayKey, a key this build already uses - F9 swings or steps the pointer, F10 presses the UI driver and the launch-override line, F12 drives the menus and the game's debug UI, Z and X step the lie, Backspace walks back to it, the four arrows steer the aim and Controls.EngineKey moves the flight selection - so the name is refused and no key repeats a throw. Name another key (G, K, L, U, O, F7) or empty for no repeat key at all"
        } elseif ($rnorm -match '^\d+$') {
            $notes += "Controls.ReplayKey is $replayKey, a number rather than a key name, and the plugin refuses it: a key enum reads 1 as the key whose value happens to be 1, which is not the digit key anyone meant to write. Name the key the input system names it - Digit1 to Digit0 for the row of digits, Numpad0 to Numpad9 for the numpad, G, K, L, U, O for the rest - or leave it empty for no repeat key"
        } elseif ($rnorm -eq $cycleName) {
            $notes += "Controls.ReplayKey is $replayKey and Controls.EngineKey is the same key, and the plugin refuses both: one press can carry only one action, and a repeat key that also moves the flight selection would do both on every press. Name them apart - G for the repeat key and P for the cycle key - or leave one of the two empty"
        } elseif ($gameBound -contains $rnorm) {
            $notes += "Controls.ReplayKey is $replayKey, a key the shipped game binds, and the plugin refuses it because that press swings a disc: repeating a throw on a key the game also uses would throw twice, change the disc or category, or start a run-up. Name a key outside the game's own (G is the default; K, L, U, O and F7 are others)"
        } elseif ($rnorm -ne 'g') {
            $notes += "Controls.ReplayKey is $replayKey rather than the default G: one press throws the last throw again, at the speed, spin, hyzer, nose, release angle above the aim and arm it left with, however it was thrown, and on the engine the selection holds at that moment rather than the engine it flew"
        }
    }
    if ($t -match '(?ms)\[Debug\].*?^\s*EnableDebugControls\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'false') {
            $notes += 'Debug.EnableDebugControls is OFF: F9, F10, F12 and Controls.ReplayKey are read by nothing, so the game''s own controls, the arrow keys, the side step and Controls.EngineKey are the whole interface and no press swings a disc nobody swung. A measurement run''s own switches (Debug.ThrowScriptFile, Debug.RecordFlight, Debug.NoWind) still do what their file asks - they are a run''s setup rather than a press. tools\mod.cmd play-normal writes it back on'
        }
    }
    # The wind off, whichever engine is selected. It is not a fifth option, so a status that
    # names an engine and not this box can describe a windy flight where the air is calm.
    if ($t -match '(?ms)\[TechDisc\].*?^\s*ForceDisableWind\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += 'TechDisc.ForceDisableWind is ON: the wind is off for whichever engine TechDisc.FlightEngine names - WeatherManager.GetWindAtPos answers calm to the game''s aerodynamics and no wind term goes on a simulated path, so the with-wind option flies its path without the wind it asks for and a disc the game''s engine flies feels still air whatever the hole''s CourseCondition says. A hole''s breeze is part of the game as shipped: tools\mod.cmd play-normal writes it off. It changes no engine and no putt, and Debug.NoWind is the harness''s own version of the same calm'
        }
    }
    # The putting box. Off is normal play - the game's own putting mode - so only the ON case is
    # worth a line: it is the one state where a Tech Disc thrown near the basket is not a putt.
    if ($t -match '(?ms)\[TechDisc\].*?^\s*PuttingUsesSelectedEngine\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += "TechDisc.PuttingUsesSelectedEngine is ON: a Tech Disc throw thrown while the game is in putting mode is thrown as the throw it was reported - its own speed, spin, hyzer, nose and launch on the disc, flown by the engine TechDisc.FlightEngine names - rather than as a game putt at a speed the game takes from the distance to the basket. A putt you swing with the game's own controls is still the game's own throw, because it is not a Tech Disc throw, and the config's Launch.* values are still refused on a putt swing. tools\mod.cmd play-normal writes it off"
        }
    }
    # The three switches the selection replaced. They answer only while TechDisc.FlightEngine
    # names nothing, and the plugin writes them back to match the engine the key names.
    if ($engine -eq '' -and ($t -match '(?ms)\[TechDisc\].*?^\s*SimulatedFlight\s*=\s*(\w+)')) {
        if ($Matches[1] -eq 'true') {
            $notes += "TechDisc.SimulatedFlight is ON while TechDisc.FlightEngine names nothing - it is one of the three switches the selection replaced, and the plugin writes it back to match the engine the key names - so a Tech Disc throw flies a path the TechDisc simulation computed, in still air (that request carries no wind) and handed back to the game at the real ground or at anything else it touches. It is put on a Tech Disc throw only: a disc thrown with the game's own controls, and a putt, fly the game's engine unmodified unless TechDisc.AlwaysUseSelectedEngine is on or a measurement run is armed. tools\mod.cmd play-normal writes the selection as TechDiscWithWind, which switches this on"
        }
    }
    # The wind on a disc flying a path. It is the one thing the path cannot have come from the
    # servers, so a status that does not say it is a flight read against the wrong air.
    if ($engine -eq '' -and ($t -match '(?ms)\[TechDisc\].*?^\s*SimulatedFlightWind\s*=\s*(\w+)')) {
        if ($Matches[1] -eq 'true') {
            $notes += "TechDisc.SimulatedFlightWind is ON while TechDisc.FlightEngine names nothing - the selection asks for a wind as TechDiscWithWind, and this switch is what asks for one in a config written before the selection - so a disc flying a simulated path is given the game's own wind terms (WindPushForce, and the drag the changed airspeed adds), so a wind moves it off the still-air path the servers returned. The wind's lift and moment halves cannot be applied - the pose is written from the path every frame. tools\mod.cmd play-normal writes the selection as TechDiscWithWind, which switches this on"
        }
    }
    # The tuned flight: the game's own aerodynamics with a fitted tuning on top. Off is normal
    # play, so only the ON case and a tuning file named by hand are worth a line.
    if ($engine -eq '' -and ($t -match '(?ms)\[TechDisc\].*?^\s*TunedFlight\s*=\s*(\w+)')) {
        if ($Matches[1] -eq 'true') {
            $notes += "TechDisc.TunedFlight is ON while TechDisc.FlightEngine names nothing - the selection names that engine as TunedBaseGameEngine, and this switch is what names it in a config written before the selection - so a disc thrown with your Tech Disc flies the game's own engine, with the fitted numbers from tuned-flight.cfg put on the disc lift, drag, moment, angle of attack, spin bleed, transverse drag, inertia and turn/fade. Your own swings and putts fly the game's aerodynamics unmodified unless TechDisc.AlwaysUseSelectedEngine is on or a measurement run is armed, and a disc comes back to unmodified numbers the moment it touches anything. tools\mod.cmd play-normal writes it off; dotnet run --project src\TechDiscPhysics -- fit writes the numbers"
        }
    }
    # The override on the rule that says which discs a flight option may be put on. Off is
    # normal play and says nothing; on is a play change worth a line.
    if ($t -match '(?ms)\[TechDisc\].*?^\s*AlwaysUseSelectedEngine\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += "TechDisc.AlwaysUseSelectedEngine is ON: the engine TechDisc.FlightEngine names flies every disc however it was thrown, the game's own swings and putts included. A disc still comes back to the game's unmodified engine the moment it touches anything. tools\mod.cmd play-normal writes it off"
        }
    }
    # A session that says it is testing an engine: the flight options then apply to every throw
    # of it, which is the difference between a measurement and a game of disc golf.
    if ($t -match '(?ms)\[Debug\].*?^\s*TestFlightEngine\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += 'Debug.TestFlightEngine is ON: this session is measuring a flight engine, so the selected engine flies every throw however it was thrown. Debug.NoWind, Debug.WindOverride, Debug.RecordFlight, Debug.ThrowScriptFile and Debug.FixDisc say the same thing. tools\mod.cmd play-normal writes them off'
        }
    }
    # The driving range: a course this mod builds at runtime, offered in layouts that differ only in
    # the air over it, and a harness key that flattens the loaded hole. The card is offered by
    # default - the flat field and its still air are what a flight here is measured against - while
    # flattening a hole of another course is a measurement run's decision, so only the ON case of that
    # key, a base layout named by hand and a layout named by hand are worth a line.
    if ($t -match '(?ms)\[TechDisc\].*?^\s*DrivingRangeCourse\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += 'TechDisc.DrivingRangeCourse is ON (the default): the Driving Range - one huge flat field with nothing on it, built at runtime over the scene and hole of another layout, and offered in four layouts that differ only in the air over it (Calm 0.0 m/s, Light Breeze 4.0 m/s, Moderate Breeze 8.0 m/s, Strong Breeze 12.0 m/s) - is offered in the game''s course lists. Playing that card and one of its layouts is the only thing it does, and every course the game ships stays in the list beside it; write it off to put the course lists back to exactly what the game ships'
        } else {
            $notes += 'TechDisc.DrivingRangeCourse is off: the Driving Range card is not in the game''s course lists, so the course lists are exactly what the game ships. The default is on, because the field''s one-height ground and still air are what this mod''s flights are measured against'
        }
    }
    if ($t -match '(?ms)\[Debug\].*?^\s*DrivingRangeOnHole\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') {
            $notes += 'Debug.DrivingRangeOnHole is ON: the hole that is loaded becomes the driving range whatever course it belongs to - its terrain off as ground and as paint, a flat plane in its place, its trees, ground detail and props cleared, nothing out of bounds, its weather the layout TechDisc.DrivingRangeLayout names (Calm at 0 m/s with that key empty). That is a measurement run''s field, not a hole to play: tools\mod.cmd play-normal writes it off'
        }
    }
    if ($t -match '(?ms)\[TechDisc\].*?^\s*DrivingRangeBaseLayout[ \t]*=[ \t]*([^\r\n]*)') {
        if ($Matches[1].Trim().Length -gt 0) { $notes += "TechDisc.DrivingRangeBaseLayout is " + $Matches[1].Trim() + " - the layout the Driving Range borrows its scene and hole from, matched loosely; empty takes the first loaded layout whose scene this build can load, preferring Canon_Park, and a name matching nothing leaves the card unadded with the reason in the log" }
    }
    if ($t -match '(?ms)\[TechDisc\].*?^\s*DrivingRangeLayout[ \t]*=[ \t]*([^\r\n]*)') {
        # Empty is the calm field, which is the first of the four layouts the DrivingRangeCourse line
        # above already names; an empty key is no line, as with the base layout and the tuning file.
        if ($Matches[1].Trim().Length -gt 0) { $notes += "TechDisc.DrivingRangeLayout is " + $Matches[1].Trim() + " - which of the Driving Range's layouts the air over the field comes from where the round names none (a Debug.DrivingRangeOnHole run); the layout pressed on the card brings its own wind and answers over this key, and a word naming none of them is said in the log with the calm field flown" }
    }
    if ($t -match '(?ms)\[TechDisc\].*?^\s*TunedFlightFile[ \t]*=[ \t]*([^\r\n]*)') {
        if ($Matches[1].Trim().Length -gt 0) { $notes += "TechDisc.TunedFlightFile is " + $Matches[1].Trim() + " - a tuning file named by hand; an empty value looks next to the mod, then in the game's data folder, then in analysis\tuned-physics\tuned-flight.cfg" }
    }
    if ($t -match '(?ms)\[Launch\].*?^\s*Enabled\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') { $notes += 'Launch.Enabled is ON (the launch override is armed at launch)' }
    }
    $sentinel = '-3.4028235E+38'
    foreach ($k in @('SpeedMph', 'HyzerAngleDeg', 'NoseAngleDeg', 'LaunchAngleDeg', 'SpinRpm', 'OffAxisTorque')) {
        if ($t -match ("(?ms)\[Launch\].*?^\s*" + $k + '\s*=\s*([^\r\n]+)')) {
            $v = $Matches[1].Trim()
            if ($v -ne $sentinel) { $notes += "Launch.$k is $v, not the game's own value" }
        }
    }
    if ($t -match '(?ms)\[Launch\].*?^\s*SpeedScale\s*=\s*([^\r\n]+)') {
        if ($Matches[1].Trim() -notmatch '^1(\.0+)?$') { $notes += "Launch.SpeedScale is $($Matches[1].Trim())" }
    }
    if ($t -match '(?ms)\[Launch\].*?^\s*AimOffsetDeg\s*=\s*([^\r\n]+)') {
        if ($Matches[1].Trim() -notmatch '^0(\.0+)?$') { $notes += "Launch.AimOffsetDeg is $($Matches[1].Trim()): the release direction is turned sideways, which a measurement run does to get off a tree" }
    }
    if ($t -match '(?ms)\[Debug\].*?^\s*EnableUIDriver\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') { $notes += "Debug.EnableUIDriver is ON (F12 drives the game's menus: a harness feature)" }
    }
    # The measurement harness: wind off, rows armed from a file, flights written to a CSV, one
    # disc pinned. Each is a harness switch and off by default, so only the on case is a line.
    foreach ($k in @('NoWind', 'RecordFlight', 'FixDisc')) {
        if ($t -match ("(?ms)\[Debug\].*?^\s*" + $k + '\s*=\s*(\w+)')) {
            if ($Matches[1] -eq 'true') { $notes += "Debug.$k is ON (measurement harness: a throw is not the game's own)" }
        }
    }
    # Read line by line, as the Lefty keys below are: BepInEx writes a description comment above
    # every key, so an empty value line matches nothing and a regex that may cross a newline
    # reads the next key's description as this key's value - which then says a measurement run is
    # armed when nothing is. Only a line that starts with the key is its value.
    foreach ($line in ($t -split "`r?`n")) {
        if ($line -match '^\s*(ThrowScriptFile|FlightLogFile|WindOverride)\s*=\s*(.*)$') {
            $v = $Matches[2].Trim()
            if ($v -and -not $v.StartsWith('#')) {
                $notes += "Debug.$($Matches[1]) is $v - a measurement run is armed, and tools\mod.cmd play-normal clears it"
            }
        }
    }
    # The lefty harness. LeftyProbe only ever logs; LeftyMode moves the player's own throwing
    # hand, which is a settings-screen toggle kept in Unity's PlayerPrefs (HKCU\Software\Spinoff
    # Games\Disc Golf Masters), not in this file - so a measurement run that set it leaves the
    # person's game standing in the other hand even after this file is put back. Say so plainly.
    # Read line by line rather than across the file: an empty LeftyMode value is the key's normal
    # state and means "untouched", and a regex that can cross a newline reads the next line's
    # text as that value.
    foreach ($line in ($t -split "`r?`n")) {
        if ($line -match '^\s*LeftyProbe\s*=\s*(\w+)') {
            if ($Matches[1] -eq 'true') { $notes += 'Debug.LeftyProbe is ON (the launch logs this build''s own side arithmetic: a harness feature that changes no play)' }
        }
        if ($line -match '^\s*LeftyMode\s*=\s*(.*)$') {
            $v = $Matches[1].Trim()
            if ($v -ne '') {
                $notes += "Debug.LeftyMode = $v is set: that launch calls SettingsManager.SetLeftyMode and moves the player's own throwing hand - the settings screen's toggle, kept in the registry rather than in this file. Nothing a throw asks about touches it, but a measurement run has to put it back: an empty value here, or the setting itself back on the game's settings screen"
            }
        }
    }
    if ($t -match '(?ms)\[TechDisc\].*?^\s*BaseUrl\s*=\s*([^\r\n]+)') {
        if ($Matches[1].Trim() -ne 'https://api.techdisc.com') {
            $notes += "TechDisc.BaseUrl is $($Matches[1].Trim()) - not the real service (a stub a test run left?)"
        }
    }
    return $notes
}

# ---- actions -------------------------------------------------------------------------

if ($Build) {
    Write-Host "== building the plugin into $DeployDir"
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build-deploy-il2cpp.ps1') `
        -RepoDir $RepoDir -DeployDir $DeployDir
    if ($LASTEXITCODE -ne 0) { throw "build-deploy-il2cpp.ps1 failed ($LASTEXITCODE)" }
}

# Install is the one action that puts the mod in. The loader and the plugin are checked before
# the ini is written, so an installed game folder always loads something rather than nothing.
function Install-Mod {
    # A recorded home can be an emptied one: uninstalling the last mod took the loader and this mod's
    # dll out of it, and the record stays so the next install comes back to the same folder rather
    # than into a checkout's scratch folder. This repo's build folder holds both, so the install
    # brings them back instead of sending the player to a build step.
    $stage = DgmPath $RepoDir '_sandbox\deploy-il2cpp'
    if ((-not (Test-Path $plugin)) -and (Test-Path (DgmPath $stage 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'))) {
        New-Item -ItemType Directory -Force -Path (DgmPath $DeployDir 'BepInEx\plugins') | Out-Null
        Copy-Item -LiteralPath (DgmPath $stage 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') `
                  -Destination $plugin -Force
        foreach ($cfg in @('tuned-flight.cfg', 'tuned-flight-all-discs.cfg')) {
            if (Test-Path (DgmPath $stage "BepInEx\config\$cfg")) {
                Copy-Item -LiteralPath (DgmPath $stage "BepInEx\config\$cfg") `
                          -Destination (DgmPath $DeployDir "BepInEx\config\$cfg") -Force
            }
        }
        Write-Host "  the plugin came from this repo's build folder $stage"
    }
    if (-not (Test-Path $plugin)) {
        throw "no TechDiscInput.Il2Cpp.dll in $DeployDir\BepInEx\plugins - run tools\build-deploy-il2cpp.ps1 (or mod.ps1 -Action install -Build)."
    }
    # The loader's own files come from a folder that holds the whole runtime: the home itself when it
    # still has one, this repo's build folder when an uninstall emptied the home.
    $loaderPackage = ''
    if ((-not (Test-Path (DgmPath $DeployDir 'BepInEx\core'))) -and (Test-Path (DgmPath $stage 'BepInEx\core'))) {
        $loaderPackage = $stage
        Write-Host "  $DeployDir has no BepInEx - this install brings the loader into it, from $stage"
    }
    elseif (-not (Test-Path (DgmPath $DeployDir 'BepInEx\core'))) {
        throw "the deploy folder $DeployDir has no BepInEx, and no folder here holds one - the mod cannot load from it. Re-run tools\build-deploy-il2cpp.ps1."
    }
    if ((-not (Is-Installed)) -or ((Game-Folder-State).IniIsLoader)) {
        # Either nothing is installed yet, or what is installed loads through the shared mod loader.
        # Both go through install-mod.ps1: it asks the loader for the game folder's two files, which
        # records this mod beside the other one and leaves the loader's own enabled line alone.
        # `-File` drops an empty argument, so the package is only passed when there is one.
        $installArgs = @('-GameDir', $GameDir, '-RepoDir', $RepoDir, '-DeployDir', $DeployDir)
        if ($loaderPackage) { $installArgs += @('-LoaderPackage', $loaderPackage) }
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') @installArgs
        if ($LASTEXITCODE -ne 0) { throw "install-mod.ps1 failed ($LASTEXITCODE)" }
        return
    }
    Write-Host "already installed in $GameDir - making sure it loads"
    # installed means loaded, and this line is what decides it: written true here too, so a
    # game folder whose ini an older build left at false is put right by the same command.
    Set-Enabled 'true'
    Write-Host "MOD IS INSTALLED for the next launch of $GameDir"
    Write-Host '  the Tech Disc is the throw source: a throw on your Tech Disc puts its numbers'
    Write-Host '  on the next disc and releases it (TechDisc.AutoThrow, on by default).'
    Write-Host "  the EA build shows a 'game modification identified' dialog on launch: press Enter."
    Write-Host '  Online play is not available while the mod is installed; solo and offline rounds are.'
    Write-Host "  In game, the box on the left edge is the link's state and the throw's numbers,"
    Write-Host "  with the side step's keys (Z, X, Backspace) on its last line."
    Write-Host "  Nothing is written while nothing is armed: with no Tech Disc throw and Launch.Enabled"
    Write-Host "  off, the game's own swing gives every throw its speed, spin, hyzer, nose and angle."
    Write-Host '  tools\mod.cmd uninstall takes the two files out; the game then starts as shipped.'
}

switch ($Action) {
    'install' { Install-Mod }

    # accepted so that an old note read at a prompt installs instead of erroring
    'enable' {
        Write-Host 'There is no switch to turn on: an installed mod loads, so this installs it.'
        Install-Mod
    }

    'disable' {
        if (-not (Is-Installed)) {
            Write-Host "nothing is installed in $GameDir - the game already starts exactly as shipped."
            $note = Game-Folder-Files-Note
            if ($note) { Write-Host "  one thing is still there: $note" }
            return
        }
        Write-Host 'There is no switch to turn off: installed means the mod loads at the next launch.'
        Write-Host '  To play the game exactly as shipped, take the mod out:'
        Write-Host "    tools\mod.cmd uninstall   (or that setup program's own Uninstall, if TechDiscMod-Setup.exe installed it)"
        Write-Host '  To keep the mod but let your own swing throw the disc, play with nothing armed:'
        Write-Host '    tools\mod.cmd play-normal'
    }

    'uninstall' {
        if ((Game-Folder-State).IniIsLoader) {
            # The loader owns the game folder's two files and the registry of what loads through it.
            # This mod's own files go, the other mod's do not, and the loader goes only with the last
            # mod - which is what this script cannot decide on its own.
            & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'loader.ps1') `
                -Verb uninstall -GameDir $GameDir -DeployDir $DeployDir
            if ($LASTEXITCODE -ne 0) {
                Write-Host ''
                Write-Host "uninstall did NOT finish (exit $LASTEXITCODE): the game folder still holds a file of this mod's."
                exit $LASTEXITCODE
            }
            return
        }
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'uninstall-mod.ps1') `
            -GameDir $GameDir -RepoDir $RepoDir
        # A delete that failed is a failed uninstall, not a done one: the exit code carries it,
        # so the control panel says "uninstall: see 'What happened'" instead of "done" and the
        # banner keeps saying what is still in the game folder.
        if ($LASTEXITCODE -ne 0) {
            Write-Host ''
            Write-Host "uninstall did NOT finish (exit $LASTEXITCODE): the game folder still holds a file of this mod's."
            Write-Host '  The mod is NOT fully uninstalled.'
            $note = Game-Folder-Files-Note
            if ($note) { Write-Host "  $note" }
            Write-Host '  tools\mod.cmd status says what is left; run uninstall again once the game is closed.'
            exit $LASTEXITCODE
        }
        $note = Game-Folder-Files-Note
        if ($note) {
            Write-Host ''
            Write-Host "the files of ours are gone, but: $note"
            Write-Host '  The game folder is not back to exactly as shipped.'
        }
    }

    'play-normal' {
        $template = Join-Path $PSScriptRoot 'normal-play.cfg'
        if (-not (Test-Path $template)) { throw "no normal-play template at $template" }
        if (-not (Test-Path $pluginCfg)) {
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $pluginCfg) | Out-Null
        }
        Copy-Item -Path $template -Destination $pluginCfg -Force
        Write-Host "the plugin's config is the normal-play one: $pluginCfg"
        Write-Host '  the launch override off, every Launch value unset, the menu driver and the'
        Write-Host '  other harness keys off, the API at its real address. Keys the plugin no longer'
        Write-Host '  reads - TechDisc.Enabled, Debug.LaunchOverrideInGameControls - go with the file,'
        Write-Host '  which is replaced whole, and so does a Debug.LeftyMode a lefty measurement left'
        Write-Host "  set - but that key only stops the next launch from moving the hand: if this file"
        Write-Host "  was written while it was on, the game's own LeftyMode setting is whatever that"
        Write-Host '  launch set it to, on the settings screen.'
        Write-Host "  a swing the game is putting with takes only a putt's numbers, whatever those keys say."
        Write-Host "  the flight engine is the app's default, TechDiscWithWind: a Tech Disc throw flies"
        Write-Host "  a path the TechDisc servers computed, with the game's wind terms on it. The panel's"
        Write-Host "  first radio, or TechDisc.FlightEngine = BaseGameEngine, is the game's own"
        Write-Host "  aerodynamics with nothing asked of the servers."
        Write-Host "  $(if ((Enabled-State) -eq 'true') { 'The mod is installed, so a Tech Disc throw throws the disc and its box shows on the left edge: tools\mod.cmd uninstall takes the mod out altogether, and the game then starts exactly as shipped.' } else { 'The mod is not installed: the game starts exactly as shipped.' })"
        Write-Host "  The play token is untouched: it lives with the game's own data, not in this file."
        $notes = Plugin-Config-Notes
        if ($notes.Count -gt 0) { Write-Host '  still holding something:'; foreach ($n in $notes) { Write-Host "    - $n" } }
    }

    'status' {
        Write-Host "game:   $GameDir"
        Write-Host 'backend: IL2CPP - the shipped EA build (BepInEx 6)'
        Write-Host "deploy: $DeployDir $(if (Test-Path $DeployDir) { '' } else { '(missing)' })"
        if (Test-Path $plugin) {
            $i = Get-Item $plugin
            Write-Host "plugin: $plugin  v$(Plugin-Version $plugin)  built $($i.LastWriteTime)"
        } else {
            Write-Host 'plugin: none staged - run tools\build-deploy-il2cpp.ps1'
        }
        # Another plugin in the same folder loads through this mod's loader, so a status that only
        # names this mod's plugin describes half of what the next launch starts. Course Studio
        # installs into this folder on purpose when this mod installed the loader first.
        $foreign = @(Get-DgmForeignPluginDlls $DeployDir)
        if ($foreign.Count -gt 0) {
            Write-Host "other plugins on this loader: $(Format-DgmForeignPlugins $foreign) - they load through"
            if ((Game-Folder-State).IniIsLoader) {
                Write-Host "  the same loader. tools\mod.cmd uninstall takes only this mod's own files out:"
                Write-Host "  that mod keeps loading from $(DgmPath $DeployDir 'BepInEx\plugins'), and the loader"
                Write-Host '  goes only when the last mod registered on it goes.'
            } else {
                Write-Host "  this mod's BepInEx, so tools\mod.cmd uninstall takes the loader out and they stop"
                Write-Host "  loading. Their files stay in $(DgmPath $DeployDir 'BepInEx\plugins') and that mod's own"
                Write-Host '  setup gives it a loader of its own.'
            }
        }
        # The loader's registry, read through the pinned loader library rather than by parsing the
        # json here: one source of truth says which mods are installed on this loader, and this repo
        # is one of them. It answers what the foreign-plugin scan above cannot - the other mod's
        # version, whether it is switched off, and which files its own uninstall would remove.
        if (Test-Path -LiteralPath (Join-Path $PSScriptRoot 'loader.ps1') -PathType Leaf) {
            $modsOut = (& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'loader.ps1') `
                -Verb mods -GameDir $GameDir -RepoDir $RepoDir 2>&1 | ForEach-Object { "$_" }) -join "`n"
            if ($LASTEXITCODE -eq 5 -or -not $modsOut.Trim()) {
                Write-Host 'loader registry: none yet - this install predates the loader repo.'
                Write-Host '  tools\loader.cmd adopt brings it under the loader and registers both mods.'
            }
            else {
                Write-Host 'mods on the loader registry (tools\loader.cmd status shows what each verb removes):'
                foreach ($line in ($modsOut -split "`r?`n" | Where-Object { $_.Trim() })) { Write-Host "  $line" }
                Write-Host '  one command switches either of them off and back: tools\loader.cmd disable -Mod <id>, '
                Write-Host '  tools\loader.cmd enable -Mod <id> - a plugin dll is renamed aside, its data is not touched.'
            }
        }
        if (Is-Installed) {
            $e = Enabled-State
            Write-Host "installed: yes  -> $(if ($e -eq 'true') { 'the mod loads at the next launch, and the Tech Disc throws' } elseif ($e -eq 'false') { 'doorstop_config.ini says enabled = false, a leftover from an older build: tools\mod.cmd install writes it back to true' } else { 'the ini has no enabled line: tools\mod.cmd install writes it' })"
            if ((Game-Folder-State).IniIsLoader) {
                Write-Host '  the ini in the game folder is the shared mod loader''s, not this mod''s own:'
                Write-Host '  tools\loader.cmd status answers for both mods, and either mod''s own uninstall'
                Write-Host '  takes its own files out - the loader goes only when the last mod does.'
            }
        } else {
            Write-Host 'installed: no (no winhttp.dll + doorstop_config.ini of ours in the game folder) - tools\mod.cmd install puts them in'
        }
        $leftover = Game-Folder-Files-Note
        if ($leftover) { Write-Host "  the game folder still holds something: $leftover" }
        Write-Host "log:    $log $(if (Test-Path $log) { '' } else { '(none yet)' })"
        Write-Host 'throw source: TECH DISC whenever the plugin is loaded - there is no switch for it,'
        Write-Host '  and no key that presses one. tools\mod.cmd uninstall takes the plugin out.'
        if ((Enabled-State) -ne 'true') {
            Write-Host '  the mod is not installed, so nothing is read and nothing is written.'
        } else {
            $armedAtLaunch = (Test-Path $pluginCfg) -and ((Get-Content $pluginCfg -Raw) -match '(?ms)\[Launch\].*?^\s*Enabled\s*=\s*true')
            Write-Host "  what is armed at the next launch: $(if ($armedAtLaunch) { "Launch.Enabled is on, so the config's values go onto every throw" } else { "nothing: the game's own swing throws until a Tech Disc throw arrives" })"
        }
        $notes = Plugin-Config-Notes
        if ($notes.Count -gt 0) {
            Write-Host '  the plugin config holds play changes beyond that:'
            foreach ($n in $notes) { Write-Host "    - $n" }
            Write-Host "  tools\mod.cmd play-normal puts that file back to the app's own play"
        }
        # Unity's persistentDataPath: LocalLow is the sibling of Local, not under it,
        # so this comes from %APPDATA%'s parent - the same rule tools\techdisc-token.ps1 uses.
        $appData = Split-Path -Parent $env:APPDATA.TrimEnd('\')
        $token = Join-Path (Join-Path $appData 'LocalLow\Spinoff Games\Disc Golf Masters\TechDiscInput') 'play-token.txt'
        Write-Host "play token: $(if (Test-Path $token) { 'present' } else { 'absent' }) in $token"
        Write-Host "  tools\techdisc-token.cmd shows it and when it expires (it never prints it)"
    }
}
