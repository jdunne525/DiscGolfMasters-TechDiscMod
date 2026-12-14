# Installs the TechDiscInput mod into a Disc Golf Masters install.
#
# Adds exactly two files to the game folder and deletes nothing:
#   winhttp.dll          Unity Doorstop shim (loaded by the game process)
#   doorstop_config.ini  points the shim at the BepInEx loader
#
# Uninstall is therefore just deleting those two files.
#
# The mod is built for the shipped EA build (Steam app 2819400), which is IL2CPP: the check
# here is GameAssembly.dll, and a folder without it is a build this mod cannot load into, so
# the script says so rather than installing into it.
#
# Where BepInEx and the plugin live - the deploy folder - is decided in this order, which is
# the order tools\dgm-paths.ps1 documents and the control panel uses too:
#   1. the game folder's own doorstop_config.ini, when it is ours (the only true answer: it
#      names wherever the loader is, whether that is the mod's own folder -
#      C:\Games\DiscGolfMasters_TechDiscMod, where TechDiscMod-Setup.exe puts it by default -
#      or a deploy folder of this repo)
#   2. a BepInEx already in the game folder, for a mod folder chosen inside the game
#   3. the mod's own folder, when these scripts run from inside one
#   4. the repo's _sandbox\deploy-il2cpp, which tools\build-deploy-il2cpp.ps1 fills
#
#   powershell -File tools\install-mod.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters"
#   powershell -File tools\install-mod.ps1                       # finds the install itself
#   powershell -File tools\install-mod.ps1 -GameDir "<install>" -DeployDir "<BepInEx folder>"
#   powershell -File tools\install-mod.ps1 -DeployDir "<staged build>" -LoaderRoot "<loader home>"
#   powershell -File tools\install-mod.ps1 -DryRun               # say what would be written
#
# An install is switched on: `enabled = true`, because there is no on/off switch to press
# afterwards - installed means the loader loads and the Tech Disc throws. A doorstop_config.ini
# that this mod did not write is left alone unless -Force says otherwise.
#
# [CmdletBinding] is not decoration: without it PowerShell takes an unknown -DryRu or -DryRun2
# as an ordinary argument and runs the install, which is the opposite of what was asked.

[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$RepoDir = '',
    [string]$DeployDir = '',
    # Where the loader lives, when it is not the deploy folder: an external deploy folder that holds
    # the loader's files, with the build staged somewhere else. Without this, an install that has to
    # bring a loader brings it into the folder holding the staged build, which on this machine meant
    # a loader - core, coreclr, the game's ini and shim - appearing inside the repo's own scratch
    # folder.
    [string]$LoaderRoot = '',
    # The folder holding the loader's own files (BepInEx core, the .NET coreclr runtime, the shim) when
    # the loader has to be brought and the deploy folder is not itself a package - which is the case
    # after a full uninstall emptied this mod's home, where the build was staged elsewhere.
    [string]$LoaderPackage = '',
    # The mod loader's manager and its command line, both pinned under vendor\mod-loader beside the
    # library. An install puts them at the loader root and gives the manager its Windows shortcut, so
    # the player who installs this mod gets the window that lists every mod on the loader - the
    # loader is never installed as a thing of its own. Pass -LoaderGui '' to install without it.
    [string]$LoaderGui = '',
    [string]$LoaderCli = '',
    # This mod's own control panel, and the setup program a person ran. Recorded on the loader so its
    # manager can reach them: the panel by running the file named here, the setup by naming it when
    # this mod's copy under the loader is gone. The manager runs the panel and never reads it - the
    # panel is this mod's program, with this mod's settings in it.
    [string]$ControlPanel = '',
    [string]$Setup = '',
    [string[]]$ShortcutDir = @(),
    [switch]$NoDesktopShortcut,
    [switch]$DryRun,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# $PSScriptRoot is not set yet when a parameter default is evaluated in an advanced
# function, so the repo is named here rather than in the default.
if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }

$DgmPluginDllName = 'TechDiscInput.Il2Cpp.dll'

# What this repo carries of the loader besides the library. A -LoaderGui '' says install without the
# window; a pinned file that is not there says the same, and the install still installs.
if (-not $PSBoundParameters.ContainsKey('LoaderGui')) {
    $pinnedGui = Join-Path (Split-Path -Parent $PSScriptRoot) 'vendor\mod-loader\DiscGolfMastersModManager.exe'
    $LoaderGui = if (Test-Path -LiteralPath $pinnedGui -PathType Leaf) { $pinnedGui } else { '' }
}
if (-not $PSBoundParameters.ContainsKey('LoaderCli')) {
    $pinnedCli = Join-Path (Split-Path -Parent $PSScriptRoot) 'vendor\mod-loader\loader-cli.ps1'
    $LoaderCli = if (Test-Path -LiteralPath $pinnedCli -PathType Leaf) { $pinnedCli } else { '' }
}

$GameDir = Find-DgmInstallDir -Chosen $GameDir
if (-not $GameDir) {
    throw "Could not find 'Disc Golf Masters.exe'. Pass -GameDir <folder containing the game>, or run the installer (tools\build-installer.ps1 makes TechDiscMod-Setup.exe)."
}
if (-not (Test-DgmIl2Cpp $GameDir)) {
    throw "$GameDir holds no GameAssembly.dll, so it is not the shipped IL2CPP build of Disc Golf Masters. The Tech Disc mod is built for the shipped build (Steam app 2819400) only."
}

if (-not $DeployDir) { $DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir }
# A path handed in relative - `_sandbox\deploy-il2cpp` - is joined against whatever folder a copy
# runs from, and the loader's own file copies then land under a mangled path inside the loader root.
# Both folders are made absolute here, so the same command answers the same way from anywhere.
if ($DeployDir) { $DeployDir = Resolve-DgmAbsPath $DeployDir }
if ($LoaderRoot) { $LoaderRoot = Resolve-DgmAbsPath $LoaderRoot }

$shimSrc = DgmPath $DeployDir 'winhttp.dll'
$loader  = DgmPath $DeployDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'
$coreclr = DgmPath $DeployDir 'dotnet\coreclr.dll'
$corlibDir = DgmPath $DeployDir 'dotnet'
# The folder the loader's files come from: the deploy folder, or the package named with
# -LoaderPackage when the build was staged away from the loader's home - which is what an install
# that follows a full uninstall needs, because that uninstall took the runtime out of the home and
# left the build in this repo's build folder.
$PackageDir = if ($LoaderPackage) { Resolve-DgmAbsPath $LoaderPackage } else { $DeployDir }
$pkgLoader  = DgmPath $PackageDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'
$pkgCoreclr = DgmPath $PackageDir 'dotnet\coreclr.dll'
if ($PackageDir -ne $DeployDir) {
    $loader = $pkgLoader
    $coreclr = $pkgCoreclr
    $corlibDir = DgmPath $PackageDir 'dotnet'
    $shimSrc = DgmPath $PackageDir 'winhttp.dll'
}
# The core and the runtime have to be somewhere this install can copy from, to bring a loader from
# it. The shim is only needed to bring one: a loader that is already in place has its shim in the
# game folder, and requiring a second copy beside its BepInEx would refuse the install of a mod
# coming second.
foreach ($p in @($loader, $coreclr)) {
    if (-not (Test-Path $p)) { throw "Missing $p - run tools\build-deploy-il2cpp.ps1 first (or unzip BepInEx 6 Unity.IL2CPP win-x64 into $PackageDir)." }
}
if (-not (Test-Path $shimSrc) -and -not (Test-Path (DgmPath $GameDir 'winhttp.dll'))) {
    throw "Missing $shimSrc - run tools\build-deploy-il2cpp.ps1 first (or unzip BepInEx 6 Unity.IL2CPP win-x64 into $PackageDir)."
}

# The loader is the DiscGolfMasters_ModLoader repo, pinned under vendor\mod-loader: it owns the game
# folder's doorstop_config.ini and winhttp.dll and keeps the registry of mods installed on it. When
# that pin is here this script asks the loader to write the two game-folder files and records this
# mod in the registry, so the other mod in the same plugin folder - Course Studio's
# CustomCourseLoader.dll - is named, enabled and uninstalled by the same registry, and this script
# never rewrites a loader file another mod is loading through. Without the pin the old path below
# writes this mod's own ini, which the loader adopts later.
$IniPath = DgmPath $GameDir 'doorstop_config.ini'
$LoaderModule = DgmPath (Split-Path -Parent $PSScriptRoot) 'vendor\mod-loader\ModLoader.ps1'
$UseLoader = Test-Path -LiteralPath $LoaderModule -PathType Leaf
if ($UseLoader) {
    # the loader library last: it defines the same names dgm-paths.ps1 defines, and the loader's
    # answers are the ones this script must use
    . $LoaderModule

    $state = Get-DgmGameFolderState -GameDir $GameDir
    if ($state.IniOwnership -eq 'foreign' -and -not $Force) {
        throw "$IniPath carries a marker the mod loader does not know, so it belongs to another mod framework. Remove it by hand, or pass -Force to write this mod's loader over it."
    }

    # The loader root is the folder the game's ini points at, when a loader is already there: the
    # mod that installed first brought it, and the mod that installs second installs onto it. The
    # deploy folder this script was pointed at is the loader's package only when there is no loader
    # yet - pointing the ini at a second loader would leave the other mod's plugin sitting in a
    # folder the game no longer reads, which is what happened when this script used $DeployDir
    # whatever the ini said.
    $foundRoot = Resolve-DgmLoaderRoot -GameDir $GameDir
    # -LoaderRoot when the caller names the loader's home; the game folder's ini when a loader is
    # already in place, because the mod that installs second installs onto it; then the mod's own
    # folder; and only last the folder the build was staged in.
    $LoaderRoot = if ($LoaderRoot) { $LoaderRoot }
                  elseif ($foundRoot -and (Test-DgmLoaderRoot $foundRoot)) { $foundRoot }
                  else { Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir }
    if (-not $LoaderRoot) { $LoaderRoot = $DeployDir }
    # A package is handed to the loader only when a loader has to be brought. A loader already here
    # needs no copy of its own files, whatever folder this script was pointed at.
    $LoaderPackage = if ($LoaderPackage) { $LoaderPackage }
                     elseif (Test-DgmLoaderRoot $LoaderRoot) { '' }
                     else { $DeployDir }
    # The plugin this install puts in the loader's plugin folder, in the order the folders mean: the
    # staging folder tools\build-deploy-il2cpp.ps1 built for an install first, then the project's own
    # build output. The deploy folder is a candidate last, because on a machine where this mod is
    # installed it is the loader's home and the file in it is the one already installed - reading it
    # first meant a fresh build never reached the plugin folder and the game kept loading the older
    # dll. The project's build output is behind the staging folder for the same reason in another
    # direction: tools\build-installer.ps1 compiles the plugin again under the version its setup
    # program is named for, and that build is for the setup, not for this install.
    $pluginCandidates = @(
        (Join-Path $RepoDir '_sandbox\deploy-il2cpp\BepInEx\plugins\TechDiscInput.Il2Cpp.dll'),
        (Join-Path $RepoDir 'bin\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.dll'),
        (Join-Path $RepoDir 'src\TechDiscInput.Il2Cpp\bin\Release\net6.0\TechDiscInput.Il2Cpp.dll'),
        (DgmPath $DeployDir ('BepInEx\plugins\' + $DgmPluginDllName))
    )
    $targetDll = DgmPath $LoaderRoot ('BepInEx\plugins\' + $DgmPluginDllName)
    $targetFull = [System.IO.Path]::GetFullPath($targetDll)
    $available = @($pluginCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
    if (-not $available) { throw "no $DgmPluginDllName to install: run tools\build-deploy-il2cpp.ps1 first." }
    $sourceDll = @($available | Where-Object { [System.IO.Path]::GetFullPath($_) -ne $targetFull } |
        Select-Object -First 1)
    if (-not $sourceDll) {
        # nothing but the file already in that folder: this install has no newer build to put there,
        # and the file that loads is the one this checkout's last build staged
        $sourceDll = $available[0]
    }

    if ($DryRun) {
        Write-Host "would ask the mod loader at $LoaderRoot for the two game-folder files, and delete nothing:"
        if ($LoaderPackage) {
            Write-Host "  winhttp.dll          copied from $shimSrc"
            Write-Host "  the loader's BepInEx core and .NET coreclr, from $LoaderPackage"
        } else {
            Write-Host "  nothing of the loader's own: a loader is already here and this mod copies no loader file"
        }
        Write-Host "  doorstop_config.ini  with enabled = true and ignore_disable_switch = true"
        Write-Host "  a registry record for TechDiscMod, naming only this mod's own files"
        foreach ($m in @(Get-DgmRegistryMods (Get-DgmModRegistry $LoaderRoot))) {
            Write-Host ("  a mod already registered here: {0} ({1})" -f $m['id'], $m['pluginPath'])
        }
        if ($targetDll -ne $sourceDll) { Write-Host "  $targetDll, copied from $sourceDll" }
        if ($LoaderGui) {
            Write-Host ("  the mod loader's manager at {0}, with its shortcut {1}" -f `
                (Get-DgmGuiExePath $LoaderRoot),
                $(if (@($ShortcutDir).Count) { (@($ShortcutDir) -join ', ') } else { 'in the Windows Start Menu and on the Desktop' }))
        }
        Write-Host "BepInEx, the plugin, its config and its log stay in $LoaderRoot."
        return
    }

    # The loader's own answer, said as lines rather than as the object it returns: an install log
    # read by a person wants the file and the verb, not a rendered hashtable.
    $loaderResult = Install-DgmLoader -GameDir $GameDir -LoaderRoot $LoaderRoot -SourceDir $LoaderPackage `
        -BroughtInBy 'TechDiscMod' -ModulePath $LoaderModule -CliPath $LoaderCli -GuiPath $LoaderGui `
        -ShortcutDirs $ShortcutDir -NoDesktop:$NoDesktopShortcut -Force:$Force
    foreach ($a in @($loaderResult.Actions)) {
        Write-Host ('  {0,-10} {1}{2}' -f $a.Action, $a.Path, $(if ($a.Reason) { " ($($a.Reason))" } else { '' }))
    }

    if ($targetDll -ne $sourceDll) {
        # The same bytes already in place is not a change: Copy-Item carries the source's timestamp
        # across, so the next install reads the file it just wrote as the newest thing here and would
        # copy it over itself and report a copy that did nothing. A run of an install twice then says
        # what it is - the plugin there is the build this checkout made.
        $sameBytes = (Test-Path -LiteralPath $targetDll -PathType Leaf) -and
                     ((Get-DgmFileHash $sourceDll) -eq (Get-DgmFileHash $targetDll))
        if (-not $sameBytes) {
            New-Item -ItemType Directory -Force -Path (DgmPath $LoaderRoot 'BepInEx\plugins') | Out-Null
            Copy-Item -LiteralPath $sourceDll -Destination $targetDll -Force
            foreach ($extra in @('tuned-flight.cfg', 'tuned-flight-all-discs.cfg')) {
                $from = @( (DgmPath $DeployDir ('BepInEx\plugins\' + $extra)), (Join-Path $RepoDir ('analysis\tuned-physics\' + $extra)) ) |
                        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
                if (-not $from) { continue }
                $to = DgmPath $LoaderRoot ('BepInEx\plugins\' + $extra)
                # On this machine the deploy folder is the loader's own home, so the file staged for
                # the install and the file the install writes are one file: PowerShell refuses to copy
                # an item onto itself and the install dies halfway. A file already where it belongs is
                # not a copy.
                if ((Resolve-DgmAbsPath $to) -ieq (Resolve-DgmAbsPath $from)) { continue }
                Copy-Item -LiteralPath $from -Destination $to -Force
            }
            Write-Host ("  {0,-10} {1} (from $sourceDll)" -f 'copy', $targetDll)
        }
        else {
            Write-Host ("  {0,-10} {1} - the plugin there is this build's file already" -f 'same', $targetDll)
        }
    }

    $recordFile = Join-Path $RepoDir '.techdisc-game-dir.txt'
    # The panel this install can point the manager at: named by the caller when a setup program put
    # one down beside itself, otherwise this checkout's own built panel, which is the panel a person
    # running an install from the repo actually has.
    if (-not $ControlPanel) {
        $builtPanel = Join-Path $RepoDir 'src\TechDiscModGui\bin\Release\net8.0-windows\TechDiscModGui.exe'
        if (Test-Path -LiteralPath $builtPanel -PathType Leaf) { $ControlPanel = $builtPanel }
    }
    $modVersion = (Get-Content -LiteralPath (Join-Path $RepoDir 'mod-version.txt') -ErrorAction SilentlyContinue | Select-Object -First 1)
    if (-not $modVersion) {
        # the string the plugin logs when it loads, which is what the loader's status and this mod's
        # panel show: the file version drops the build the plugin was stamped with
        $versionInfo = (Get-Item -LiteralPath $targetDll).VersionInfo
        $modVersion = [string]$versionInfo.ProductVersion
        if (-not $modVersion) { $modVersion = [string]$versionInfo.FileVersion }
    }
    $recordResult = Register-DgmMod -GameDir $GameDir -LoaderRoot $LoaderRoot -ModId 'techdiscmod' -Name 'TechDiscMod' `
        -Version $modVersion -PluginPath $targetDll -Files @($targetDll) `
        -Keep @((DgmPath $LoaderRoot 'BepInEx\config\com.techdisc.input.cfg'), (DgmPath $LoaderRoot 'BepInEx\LogOutput.log')) `
        -Installer 'tools\install-mod.ps1' -RecordFile $recordFile -ControlPanel $ControlPanel
    Write-Host ('  {0,-10} {1} v{2}' -f 'registered', $recordResult.Mod['id'], $recordResult.Mod['version'])
    Write-Host ('  {0,-10} {1}' -f $recordResult.Write['Action'], $recordResult.Write['Path'])
    # The manager is recorded with the loader rather than with this mod, so a mod's uninstall leaves
    # it for the other mod and the loader's removal - the last mod's uninstall - takes it out.
    if ($recordResult.Registry) {
        Set-DgmLoaderGuiRecord -LoaderRoot $LoaderRoot -Registry $recordResult.Registry `
            -Exe $loaderResult.Gui.Exe -Shortcuts @($loaderResult.Gui.Shortcuts) | Out-Null
    }
    # What this mod leaves in the loader, so the manager can put it back after it is uninstalled - by
    # then this mod's own folder may be gone, and the manager is the loader's file, which stays.
    $offer = Set-DgmModOffer -LoaderRoot $LoaderRoot -ModId 'techdiscmod' -Name 'TechDiscMod' `
        -Version $modVersion -Payload @($sourceDll) `
        -PayloadDest @((DgmPath 'BepInEx\plugins' $DgmPluginDllName)) `
        -PluginDest (DgmPath 'BepInEx\plugins' $DgmPluginDllName) `
        -Keep @((DgmPath $LoaderRoot 'BepInEx\config\com.techdisc.input.cfg'), (DgmPath $LoaderRoot 'BepInEx\LogOutput.log')) `
        -ControlPanel $ControlPanel -Setup $Setup -RecordFile $recordFile
    foreach ($offerAction in @($offer.Actions)) {
        Write-Host ('  {0,-10} {1}' -f $offerAction.Action, $offerAction.Path)
    }
    # The switch is the player's and it survives an update: this install's dll takes the name the
    # record says - renamed aside when the mod is switched off - and one file is left, not a dll
    # beside its own renamed copy. The loader's library decides it, so both mods agree.
    foreach ($switchAction in @(Sync-DgmPluginSwitch -LoaderRoot $LoaderRoot -ModId 'techdiscmod' -PluginPath $targetDll)) {
        Write-Host ('  {0,-10} {1}' -f $switchAction.Action,
            $(if ($switchAction.From) { "$($switchAction.From) -> $($switchAction.To)" } else { $switchAction.Path }))
    }
    Set-Content -LiteralPath $recordFile -Value $GameDir -Encoding ASCII
    $loaderStatus = Get-DgmLoaderStatus -GameDir $GameDir -LoaderRoot $LoaderRoot
    Write-Host ('mods on this loader: ' + (@($loaderStatus.Mods | ForEach-Object { $_.Id }) -join ', '))
    foreach ($m in @($loaderStatus.Mods)) {
        if ($m.Id -eq 'techdiscmod') { continue }
        Write-Host ("  {0} is untouched by this install and loads beside it: tools\loader.cmd status lists both" -f $m.Id)
    }
}

$marker = "$DgmDoorstopMarker (generated by tools\install-mod.ps1)"

# Somebody else's mod framework in this folder is not ours to replace.
if ((Test-Path $IniPath) -and -not $Force -and -not $UseLoader) {
    $Existing = Get-Content $IniPath -Raw -ErrorAction SilentlyContinue
    if (-not $Existing -or -not $Existing.Contains($DgmDoorstopMarker)) {
        throw "$IniPath is already there and does not carry this mod's marker, so it belongs to something else. Remove it by hand, or pass -Force to write this mod's loader over it."
    }
}

# Installed means loaded: this is the line that decides it, written true here and by the setup
# program and by nothing else.
$Enabled = 'true'

# BepInEx 6: doorstop hands the process to BepInEx.Unity.IL2CPP, which starts the bundled
# .NET 6 coreclr and builds the game's IL2CPP domain from the metadata.
#
# ignore_disable_switch is true so that a stray DOORSTOP_DISABLE cannot switch the mod off. Steam
# picks that variable up when it is restarted from inside a modded game - a modded game asking
# Steam to restart leaves its own environment in Steam, and Steam hands it to every game it
# launches - and then the loader loads, says nothing and installs no plugin, with nothing about
# this install changed. `enabled = $Enabled` and the two files in the game folder are the only
# switches this mod answers to.
$ini = @"
$marker
[General]
enabled = $Enabled
target_assembly=$loader
redirect_output_log = false
boot_config_override =
ignore_disable_switch = true

[UnityMono]
dll_search_path_override =
debug_enabled = false
debug_address = 127.0.0.1:10000
debug_suspend = false

[Il2Cpp]
coreclr_path=$coreclr
corlib_dir=$corlibDir
"@

if ($DryRun -and -not $UseLoader) {
    Write-Host "would add two files to $GameDir and delete nothing:"
    Write-Host "  winhttp.dll          copied from $shimSrc"
    Write-Host "  doorstop_config.ini  with enabled = $Enabled, pointing at $loader"
    Write-Host "BepInEx, the plugin, its config and its log stay in $DeployDir."
    return
}

if (-not $UseLoader) {
    Copy-Item $shimSrc (DgmPath $GameDir 'winhttp.dll') -Force
    Set-Content -Path $IniPath -Value $ini -Encoding ASCII
}

# Where the loader went, recorded for the next run: an uninstall of both mods takes the game
# folder's ini out, and without this record the next install answers the repo's own staging folder
# and brings a loader into it. mod-home.txt is gitignored - it names this machine, not the source.
$installedHome = $(if ($UseLoader) { $LoaderRoot } else { $DeployDir })
$homeRecord = Set-DgmModHomeRecord -RepoDir $RepoDir -DeployDir $installedHome
if ($homeRecord) { Write-Host ('  {0,-10} {1}' -f 'mod-home', $homeRecord) }

Write-Host "Mod installed into $GameDir"
Write-Host "  backend: IL2CPP (BepInEx 6)"
Write-Host "  loader:  $(if ($UseLoader) { $LoaderRoot } else { $loader })"
Write-Host "  plugins: $(DgmPath $(if ($UseLoader) { $LoaderRoot } else { $DeployDir }) 'BepInEx\plugins')"
Write-Host "  log:     $(DgmPath $(if ($UseLoader) { $LoaderRoot } else { $DeployDir }) 'BepInEx\LogOutput.log')"
Write-Host "  switch:  enabled = $Enabled - the mod loads at the next launch"
Write-Host ''
Write-Host 'Start the game from Steam (the Steam client must be logged in, or the game'
Write-Host 'exits with "SteamAPI_Init() failed"). The EA build shows a "game modification'
Write-Host 'identified" dialog on launch: Enter dismisses it, and only online play is lost.'
Write-Host ''
Write-Host 'Paste your Tech Disc Play token once, or the mod loads and reads nothing:'
Write-Host '  the control panel, or  tools\techdisc-token.cmd -Token "<token>"'
Write-Host 'What is installed is answered by:'
Write-Host '  tools\mod.cmd status      what is installed, and what the next launch does'
Write-Host '  tools\mod.cmd uninstall   the game starts exactly as shipped again'
Write-Host 'In game: a small box on the left edge says TECH DISC, with the link''s state and'
Write-Host 'the throw''s numbers under it - the launch angle with the aim it is added to - and'
Write-Host 'the side step''s keys on its last line. F9 held >= 0.6 s fires one scripted throw,'
Write-Host 'F10 logs throw-input samples, F12 is the harness UI driver.'
