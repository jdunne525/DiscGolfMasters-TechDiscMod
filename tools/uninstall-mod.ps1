# Removes the TechDiscInput install from a game folder: deletes only the two files
# install-mod.ps1 added, and says plainly when a file could not be deleted.
#
# An install made by TechDiscMod-Setup.exe holds more than those two files - BepInEx, the
# plugin, the .NET coreclr the loader starts, and the panel, all of them in the mod's own
# folder - and this script deliberately still removes only the two switch files, so a
# half-removed mod cannot leave a game folder with a shim pointing at a deleted loader.
# Taking the installer's files out is that installer's own uninstaller, which knows every
# file it put down.
#
#   powershell -File tools\uninstall-mod.ps1 -GameDir "G:\Games\steam_joe\steamapps\common\Disc Golf Masters"
#   powershell -File tools\uninstall-mod.ps1 -DryRun     # say what would be deleted
#   powershell -File tools\uninstall-mod.ps1 -Force      # take a winhttp.dll the witnesses
#                                                        # cannot claim, once you have looked at it.
#                                                        # A doorstop_config.ini without this mod's
#                                                        # marker is never deleted, -Force or not.
#
# Three things this script has to get right, because a game folder can be left half-uninstalled
# and a person has to be able to finish the job:
#
# 1. The shim goes first, and the ini only after it. The ini's marker line is the record that
#    those two files are ours, so deleting it while a running game holds winhttp.dll would
#    remove the record and leave the file: the game folder would read as fully uninstalled while
#    still holding a loader, and the next uninstall run - finding no ini - would have nothing to
#    go on. Leaving both files in place when the shim will not go is the honest state: the mod
#    still reads as installed, and the same command finishes once the game is closed.
# 2. Deleting is verified by looking for the file afterwards, not by assuming a call that
#    returned did that. A dll the game has loaded cannot be deleted, and that is reported as a
#    failure with a nonzero exit code rather than as "removed".
# 3. A leftover winhttp.dll with no ini beside it - the state an earlier version of this script
#    left behind - is still removed, on the two witnesses in tools\dgm-paths.ps1: the file is a
#    doorstop loader and this mod's files are here for this game. Without both it is left alone,
#    and the game folder is described as what it is rather than called uninstalled.
#
# [CmdletBinding] is not decoration: without it PowerShell reads an unknown -DryRu as an
# ordinary argument and deletes the files anyway.

[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$RepoDir = '',
    [switch]$DryRun,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# $PSScriptRoot is not set yet when a parameter default is evaluated in an advanced
# function, so the repo is named here rather than in the default.
if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }

$GameDir = Find-DgmInstallDir -Chosen $GameDir
if (-not $GameDir) { throw 'Pass -GameDir <folder containing the game>.' }

$DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir
$state = Get-DgmGameFolderState -GameDir $GameDir -DeployDir $DeployDir
$ini = $state.IniPath
$shim = $state.ShimPath

# ---- the words the person reads ----------------------------------------------------------

function Say-Leftovers([string[]]$paths) {
    foreach ($p in $paths) { Write-Host "  still in the game folder: $p" }
}

# What holds a file that will not delete. A loaded dll is held by the process that loaded it,
# and here that is the game; naming it is the difference between a failure and a dead end.
function Say-WhoHoldsIt {
    $procs = @(Get-DgmGameProcess)
    if ($procs.Count -gt 0) {
        Write-Host "  $DgmProcessName is running (pid $($procs[0].Id)) and a running game holds the loader it"
        Write-Host '  loaded. Close the game, then run uninstall again - it takes out what is left.'
    }
    else {
        Write-Host '  something else holds that file, or the folder will not allow the delete.'
        Write-Host '  Run uninstall again; if it still will not go, delete that file yourself.'
    }
}

# Remove one file and verify it by looking for it again. Returns $null when the file is gone,
# the reason it is not when it is still there.
function Remove-Verified([string]$Path) {
    $errorText = $null
    try {
        Remove-Item -LiteralPath $Path -Force -ErrorAction Stop
    } catch {
        $errorText = $_.Exception.Message
    }
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    if (-not $errorText) { $errorText = 'the delete reported no error and the file is still there' }
    return $errorText
}

# ---- what is there -----------------------------------------------------------------------

if ((-not $state.ShimPresent) -and (-not $state.IniPresent)) {
    Write-Host "nothing of this mod's in $GameDir - the game starts exactly as shipped."
    Write-Host "BepInEx and the plugin stay in $DeployDir - delete that folder too if you want it gone."
    $sharing = @(Get-DgmForeignPluginDlls $DeployDir)
    if ($sharing.Count -gt 0) {
        Write-Host "  $(Format-DgmForeignPlugins $sharing) is in that folder as well: it loads through this"
        Write-Host '  mod''s loader, so deleting the folder takes that mod''s plugin, its courses and its'
        Write-Host '  maps out too. Take that mod out first if it is not yours to keep.'
    }
    Write-Host "An install made by TechDiscMod-Setup.exe is removed by that setup program's own Uninstall,"
    Write-Host 'which takes out every file it put down.'
    exit 0
}

$claim = $state.ShimClaim

# An ini that is not ours means somebody else's mod framework owns that folder, including any
# winhttp.dll beside it. Nothing is touched.
if ($claim -eq 'not-ours') {
    Write-Warning "$ini is not ours (no marker) - left alone, and so is any winhttp.dll beside it. Remove them by hand if you installed a mod framework yourself."
    exit 0
}

# A winhttp.dll that is not a loader at all is the game's own file - a Steam verify or a game
# update puts the Windows library back under that name. Nothing of this mod is in the folder, and
# it is not ours to delete.
if ($claim -eq 'not-doorstop') {
    Write-Host "winhttp.dll in $GameDir is not a doorstop loader - it reads as the Windows library."
    Write-Host '  Nothing of this mod is left in the game folder and the game starts as shipped. That'
    Write-Host '  file stays: it is the game''s, not ours to delete.'
    exit 0
}

# A winhttp.dll with no ini beside it that the witnesses cannot claim: it is a loader somebody put
# there, and this script has no record saying it was this one. Say so rather than delete it,
# unless -Force was given - which is the person saying they looked and it is ours.
if ($claim -eq 'unknown') {
    Write-Host "winhttp.dll is in $GameDir with no doorstop_config.ini beside it, and nothing here says it came from this mod:"
    Write-Host "  it reads as a doorstop loader, but $(if ($state.ModFilesSeen) { 'this mod''s files are not here for this game' } else { 'this mod''s files are nowhere near it' })."
    if (-not $Force) {
        Write-Host '  It is left alone. If you know it came from a Tech Disc install, delete it yourself,'
        Write-Host '  or run this with -Force to take it out anyway.'
        Write-Host '  Until it is gone the game folder is not back to exactly as shipped, though nothing'
        Write-Host '  loads from it while there is no doorstop_config.ini naming a loader.'
        exit 0
    }
    Write-Host '  -Force was given, so it is taken out.'
}

# Our ini beside a winhttp.dll that is not a loader: Steam put its own winhttp.dll back over the
# shim after a verify or an update, which is the state installer\README-installed.txt tells a
# person to expect. The config this mod wrote goes; the library beside it is the game's own file
# and stays - deleting it would take a file Steam owns and owes.
if ($claim -eq 'ours-ini-only') {
    Write-Host "doorstop_config.ini in the game folder is this mod's, but the winhttp.dll beside it"
    Write-Host "  is not a loader - it reads as '$($state.ShimContent)', which is the game's own winhttp.dll."
    Write-Host '  Nothing loads from that pair. The ini goes and that file stays.'
}

$takeShim = $state.ShimPresent -and $state.LoaderIsOurs -and
    (($claim -eq 'ours') -or ($claim -eq 'ours-leftover') -or $Force)
# An ini without this mod's marker belongs to another mod framework and goes never, -Force or
# not: -Force is about the loader this script cannot identify, not about somebody's config file.
$takeIni = $state.IniPresent -and $state.IniIsOurs

if ($claim -eq 'ours-leftover') {
    Write-Host "a half-uninstalled install: winhttp.dll is in the game folder and its doorstop_config.ini"
    Write-Host '  is gone, so nothing loads at the next launch, but the game folder is not back to as shipped.'
}

# Another plugin in this loader's own folder loads through the loader these two files switch on.
# Nothing of that plugin is touched - this script deletes two files in a game folder and nothing
# else - but taking them out stops that mod loading, which is worth saying before the delete
# rather than after it. Course Studio documents exactly this: "Removing TechDiscMod's loader also
# stops Course Studio."
$foreign = @(Get-DgmForeignPluginDlls $DeployDir)
if ($foreign.Count -gt 0) {
    Write-Host "another mod loads through this loader: $(Format-DgmForeignPlugins $foreign)"
    Write-Host "  its files stay in $(DgmPath $DeployDir 'BepInEx\plugins') and nothing here touches them;"
    Write-Host '  with the game folder''s two files gone nothing starts that loader, so that mod loads'
    Write-Host '  nothing until its own setup gives it a loader of its own.'
}

if ($DryRun) {
    $what = @()
    if ($takeShim) { $what += "would delete $shim" }
    if ($takeIni) { $what += "would delete $ini" }
    if ($what.Count -eq 0) { $what = @('nothing: what is in that folder is not ours to delete') }
    Write-Host ($what -join ' and ')
    Write-Host 'the shim first and the ini only after it, so a delete that fails leaves the pair'
    Write-Host '  readable as this mod''s rather than half gone.'
    Write-Host 'nothing else: this is the whole install in a game folder.'
    exit 0
}

# ---- delete them -------------------------------------------------------------------------

$left = @()

# The shim goes first. If it will not go, the ini stays: the marker in it is what says the
# leftover belongs to this mod, and the same command then finishes the job with nothing to guess.
if ($takeShim) {
    $why = Remove-Verified $shim
    if ($why) {
        Write-Host "! could not delete $shim"
        Write-Host "  $why"
        $left += $shim
    }
    else {
        Write-Host "removed $shim"
    }
}

if ($takeIni -and (($left.Count -eq 0) -or (-not $state.ShimPresent))) {
    $why = Remove-Verified $ini
    if ($why) {
        Write-Host "! could not delete $ini"
        Write-Host "  $why"
        $left += $ini
    }
    else {
        Write-Host "removed $ini"
    }
}
elseif ($takeIni) {
    Write-Host "kept $ini for now: it is the record that the winhttp.dll beside it is this mod's,"
    Write-Host '  and it goes with that file when the delete succeeds.'
}

if ($left.Count -gt 0) {
    Write-Host ''
    Write-Host 'UNINSTALL DID NOT FINISH - the mod is not fully uninstalled.'
    Say-Leftovers $left
    Say-WhoHoldsIt
    Write-Host '  tools\mod.cmd status says what is left, and running uninstall again once the'
    Write-Host '  game is closed takes it out. Nothing here has been called a success.'
    exit 1
}

Write-Host "the game folder holds neither of this mod's two files: the game starts exactly as shipped."
if ($state.ShimPresent -and (-not $state.LoaderIsOurs)) {
    Write-Host "  $shim stays: it is the game's own winhttp.dll, not this mod's loader."
}
Write-Host "BepInEx and the plugin stay in $DeployDir - delete that folder too if you want it gone."
if ($foreign.Count -gt 0) {
    Write-Host "  $(Format-DgmForeignPlugins $foreign) is in that folder too, and nothing loads it now that"
    Write-Host "  no doorstop_config.ini names a loader. That mod's own setup gives it one."
}
Write-Host "An install made by TechDiscMod-Setup.exe is removed by that setup program's own Uninstall,"
Write-Host 'which takes out every file it put down.'
exit 0
