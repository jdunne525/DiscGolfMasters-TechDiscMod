# mod.ps1 - turn the TechDisc mod on and off, in one command, without copying files
# by hand.
#
#   tools\mod.cmd status              what is installed where, and whether it is on
#   tools\mod.cmd install             put the mod's two files in the game folder (off)
#   tools\mod.cmd enable              inject on the next launch (a running game is unaffected)
#   tools\mod.cmd disable             stop injecting: the game launches exactly as Valve
#                                     shipped it, and the mod's files stay put
#   tools\mod.cmd uninstall           delete those two files again (nothing else is deleted)
#   tools\mod.cmd play-normal         the plugin's config back to the game's own play: the
#                                     launch override off, the harness keys off. What a test run
#                                     left in the file goes with it.
#
# One switch, in the game folder:
#   doorstop_config.ini - does BepInEx load at all?  enable/disable.
# While BepInEx is not loaded nothing of the mod runs. There is no second switch: the Tech
# Disc is the throw source whenever the plugin is loaded, and there is no key and no config
# key that hands the throw back to the game's own controls - tools\mod.cmd disable takes the
# plugin out, which is the game exactly as shipped. What the plugin's config still decides is
# which numbers go onto which disc (Launch.Enabled and the Launch.* values, and the TechDisc
# keys), and LaunchOverride.Writes is the rule that says whether a throw is written at all:
# nothing armed - no Tech Disc throw and Launch.Enabled off - and the game's own swing throws.
#
# Enabling and disabling is a one-line change in the game folder's doorstop_config.ini:
# `enabled = true` hands the process to BepInEx, `enabled = false` leaves it alone. That
# is why turning the mod off does not need a rebuild, a Steam verify, or the deploy folder
# to be present - and why it survives a game update (re-run install after an update, then
# regenerate the proxies and rebuild the plugin).
#
# The two files it adds are winhttp.dll (Unity's doorstop shim) and doorstop_config.ini
# (which says where BepInEx lives). Everything else - BepInEx, the plugin dll, its config,
# its logs - stays in the deploy folder, so the game folder is only ever two files bigger
# and uninstall removes exactly those. For an install made by TechDiscMod-Setup.exe the
# deploy folder is the game folder itself, and that is read out of the ini rather than
# assumed, which is what makes these commands work on either layout.
#
# The mod is built for the shipped IL2CPP build (Steam app 2819400); an install without
# GameAssembly.dll is not that build and is refused.
#
# The .cmd wrappers in this folder run this script with -ExecutionPolicy Bypass, which is
# what a machine where "running scripts is disabled" needs.
#
#   powershell -File tools\mod.ps1 -Action enable
#   powershell -File tools\mod.ps1 -Action install -GameDir "D:\SteamLibrary\steamapps\common\Disc Golf Masters"
#   powershell -File tools\mod.ps1 -Action enable -Build

param(
    [ValidateSet('status', 'install', 'uninstall', 'enable', 'disable', 'play-normal')]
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

function Is-Installed {
    (Test-Path $ini) -and ((Get-Content $ini -Raw) -match [regex]::Escape($marker)) -and (Test-Path $shim)
}

function Enabled-State {
    if (-not (Test-Path $ini)) { return $null }
    $t = Get-Content $ini -Raw
    if ($t -match '(?m)^\s*enabled\s*=\s*(\w+)') { return $Matches[1].ToLower() }
    return $null
}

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
    if ($t -match '(?ms)\[TechDisc\].*?^\s*Enabled\s*=\s*(\w+)') {
        $notes += "TechDisc.Enabled = $($Matches[1]) is a key the plugin no longer reads: the Tech Disc is the throw source. tools\mod.cmd play-normal writes the file without it"
    }
    if ($t -match '(?ms)\[Debug\].*?^\s*LaunchOverrideInGameControls\s*=\s*(\w+)') {
        $notes += "Debug.LaunchOverrideInGameControls = $($Matches[1]) is a key the plugin no longer reads: there is no harness exception to the write rule"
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
    if ($t -match '(?ms)\[Debug\].*?^\s*EnableUIDriver\s*=\s*(\w+)') {
        if ($Matches[1] -eq 'true') { $notes += "Debug.EnableUIDriver is ON (F12 drives the game's menus: a harness feature)" }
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

switch ($Action) {
    'install' {
        if (-not (Is-Installed)) {
            & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
                -GameDir $GameDir -RepoDir $RepoDir -DeployDir $DeployDir
            if ($LASTEXITCODE -ne 0) { throw "install-mod.ps1 failed ($LASTEXITCODE)" }
        }
        else { Write-Host "already installed in $GameDir" }
        # a fresh install starts off: two extra files that do nothing until enabled
        Set-Enabled 'false'
        Write-Host "the mod is installed and OFF. tools\mod.cmd enable turns it on."
    }

    'uninstall' {
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'uninstall-mod.ps1') `
            -GameDir $GameDir -RepoDir $RepoDir
    }

    'enable' {
        if (-not (Is-Installed)) {
            & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
                -GameDir $GameDir -RepoDir $RepoDir -DeployDir $DeployDir
            if ($LASTEXITCODE -ne 0) { throw "install-mod.ps1 failed ($LASTEXITCODE)" }
        }
        if (-not (Test-Path $plugin)) {
            throw "no TechDiscInput.Il2Cpp.dll in $DeployDir\BepInEx\plugins - run tools\build-deploy-il2cpp.ps1 (or mod.ps1 -Action enable -Build)."
        }
        if (-not (Test-Path (DgmPath $DeployDir 'BepInEx\core'))) {
            throw "the deploy folder $DeployDir has no BepInEx - the mod cannot load from it. Re-run tools\build-deploy-il2cpp.ps1."
        }
        Set-Enabled 'true'
        Write-Host "MOD IS ON for the next launch of $GameDir"
        Write-Host '  the Tech Disc is the throw source: a throw on your Tech Disc puts its numbers'
        Write-Host '  on the next disc and releases it (TechDisc.AutoThrow, on by default).'
        Write-Host "  the EA build shows a 'game modification identified' dialog on launch: press Enter."
        Write-Host "  Online play is not available while the mod is on; solo and offline rounds are."
        Write-Host "  In game, the box on the left edge is the link's state and the throw's numbers,"
        Write-Host "  with the side step's keys (Z, X, Backspace) on its last line."
        Write-Host "  Nothing is written while nothing is armed: with no Tech Disc throw and Launch.Enabled"
        Write-Host "  off, the game's own swing gives every throw its speed, spin, hyzer, nose and angle."
        Write-Host "  Turn it off again with tools\mod.cmd disable (the game then starts as shipped)."
    }

    'disable' {
        if (-not (Is-Installed)) { Write-Host "nothing is installed in $GameDir - nothing to disable."; return }
        Set-Enabled 'false'
        Write-Host "MOD IS OFF. The game launches exactly as shipped; the mod's files stay in place."
        Write-Host "  Bring it back with tools\mod.cmd enable."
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
        Write-Host '  which is replaced whole.'
        Write-Host "  a swing the game is putting with takes only a putt's numbers, whatever those keys say."
        Write-Host "  $(if ((Enabled-State) -eq 'true') { 'The mod is still loaded, so a Tech Disc throw still throws the disc and its box shows on the left edge: tools\mod.cmd disable takes the mod out altogether, and the game then starts exactly as shipped.' } else { 'The mod is not loaded: the game starts exactly as shipped.' })"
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
            Write-Host "plugin: $plugin  built $($i.LastWriteTime)"
        } else {
            Write-Host 'plugin: none staged - run tools\build-deploy-il2cpp.ps1'
        }
        if (Is-Installed) {
            $e = Enabled-State
            Write-Host "installed: yes, doorstop enabled = $e  -> $(if ($e -eq 'true') { 'MOD ON for the next launch' } elseif ($e -eq 'false') { 'mod OFF (files present, game untouched)' } else { 'the ini has no enabled line' })"
        } else {
            Write-Host 'installed: no (no winhttp.dll + doorstop_config.ini of ours in the game folder)'
        }
        Write-Host "log:    $log $(if (Test-Path $log) { '' } else { '(none yet)' })"
        Write-Host 'throw source: TECH DISC whenever the plugin is loaded - there is no switch for it,'
        Write-Host '  and no key that presses one. tools\mod.cmd disable takes the plugin out.'
        if ((Enabled-State) -ne 'true') {
            Write-Host '  the mod is not loaded, so nothing is read and nothing is written.'
        } else {
            $armedAtLaunch = (Test-Path $pluginCfg) -and ((Get-Content $pluginCfg -Raw) -match '(?ms)\[Launch\].*?^\s*Enabled\s*=\s*true')
            Write-Host "  what is armed at the next launch: $(if ($armedAtLaunch) { "Launch.Enabled is on, so the config's values go onto every throw" } else { "nothing: the game's own swing throws until a Tech Disc throw arrives" })"
        }
        $notes = Plugin-Config-Notes
        if ($notes.Count -gt 0) {
            Write-Host '  the plugin config holds play changes beyond that:'
            foreach ($n in $notes) { Write-Host "    - $n" }
            Write-Host "  tools\mod.cmd play-normal puts that file back to the game's own play"
        }
        # Unity's persistentDataPath: LocalLow is the sibling of Local, not under it,
        # so this comes from %APPDATA%'s parent - the same rule tools\techdisc-token.ps1 uses.
        $appData = Split-Path -Parent $env:APPDATA.TrimEnd('\')
        $token = Join-Path (Join-Path $appData 'LocalLow\Spinoff Games\Disc Golf Masters\TechDiscInput') 'play-token.txt'
        Write-Host "play token: $(if (Test-Path $token) { 'present' } else { 'absent' }) in $token"
        Write-Host "  tools\techdisc-token.cmd shows it and when it expires (it never prints it)"
    }
}
