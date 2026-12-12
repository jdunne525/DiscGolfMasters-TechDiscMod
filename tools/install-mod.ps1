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
    [switch]$DryRun,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# $PSScriptRoot is not set yet when a parameter default is evaluated in an advanced
# function, so the repo is named here rather than in the default.
if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }

$DgmPluginDllName = 'TechDiscInput.Il2Cpp.dll'

$GameDir = Find-DgmInstallDir -Chosen $GameDir
if (-not $GameDir) {
    throw "Could not find 'Disc Golf Masters.exe'. Pass -GameDir <folder containing the game>, or run the installer (tools\build-installer.ps1 makes TechDiscMod-Setup.exe)."
}
if (-not (Test-DgmIl2Cpp $GameDir)) {
    throw "$GameDir holds no GameAssembly.dll, so it is not the shipped IL2CPP build of Disc Golf Masters. The Tech Disc mod is built for the shipped build (Steam app 2819400) only."
}

if (-not $DeployDir) { $DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir }

$shimSrc = DgmPath $DeployDir 'winhttp.dll'
$loader  = DgmPath $DeployDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'
$coreclr = DgmPath $DeployDir 'dotnet\coreclr.dll'
$corlibDir = DgmPath $DeployDir 'dotnet'
foreach ($p in @($shimSrc, $loader, $coreclr)) {
    if (-not (Test-Path $p)) { throw "Missing $p - run tools\build-deploy-il2cpp.ps1 first (or unzip BepInEx 6 Unity.IL2CPP win-x64 into $DeployDir)." }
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

    if ($DryRun) {
        $planRoot = Resolve-DgmLoaderRoot -GameDir $GameDir -Requested $DeployDir
        Write-Host "would ask the mod loader at $planRoot for the two game-folder files, and delete nothing:"
        Write-Host "  winhttp.dll          copied from $shimSrc"
        Write-Host "  doorstop_config.ini  with enabled = true and ignore_disable_switch = true, pointing at $loader"
        Write-Host '  a registry record for TechDiscMod, naming only this mod''s own files'
        foreach ($m in @(Get-DgmRegistryMods (Get-DgmModRegistry $planRoot))) {
            Write-Host ("  a mod already registered here: {0} ({1})" -f $m['id'], $m['pluginPath'])
        }
        Write-Host "BepInEx, the plugin, its config and its log stay in $DeployDir."
        return
    }

    $switch = Write-DgmLoaderSwitch -GameDir $GameDir -LoaderRoot $DeployDir -BroughtInBy 'TechDiscMod' `
        -SourceShim $shimSrc -Force:$Force
    foreach ($a in @($switch.Actions)) { Write-Host ("  {0,-10} {1}" -f $a.Action, $a.Path) }

    $targetDll = DgmPath $DeployDir ('BepInEx\plugins\' + $DgmPluginDllName)
    $recordFile = Join-Path $RepoDir '.techdisc-game-dir.txt'
    Register-DgmMod -GameDir $GameDir -LoaderRoot $DeployDir -ModId 'techdiscmod' -Name 'TechDiscMod' `
        -PluginPath $targetDll -Files @($targetDll) `
        -Keep @((DgmPath $DeployDir 'BepInEx\config\com.techdisc.input.cfg'), (DgmPath $DeployDir 'BepInEx\LogOutput.log')) `
        -Installer 'tools\install-mod.ps1' -RecordFile $recordFile | Out-Host
    Set-Content -LiteralPath $recordFile -Value $GameDir -Encoding ASCII
    $loaderStatus = Get-DgmLoaderStatus -GameDir $GameDir -LoaderRoot $DeployDir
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

Write-Host "Mod installed into $GameDir"
Write-Host "  backend: IL2CPP (BepInEx 6)"
Write-Host "  loader:  $loader"
Write-Host "  plugins: $(DgmPath $DeployDir 'BepInEx\plugins')"
Write-Host "  log:     $(DgmPath $DeployDir 'BepInEx\LogOutput.log')"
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
