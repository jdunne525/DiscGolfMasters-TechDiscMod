# uninstall-test.ps1 - the checks on taking the mod out of a game folder, run against a scratch
# folder shaped like an install rather than anyone's game.
#
#   tools\uninstall-test.cmd
#   powershell -File tools\uninstall-test.ps1
#
# What it holds tools\uninstall-mod.ps1 to is the three states a game folder can be left in:
#   installed                    both files go, exit 0
#   half uninstalled             a winhttp.dll with no doorstop_config.ini beside it - the state
#                                an uninstall that deleted the ini first left behind - still goes,
#                                exit 0
#   a file that will not delete  a held file is reported as a failure with a nonzero exit, the ini
#                                is kept so the leftover still reads as this mod's, and the next
#                                run - once the file is free - finishes the job
# Plus the ownership rule that keeps another mod framework's files - and the game's own
# winhttp.dll, which a Steam verify puts back over the loader - exactly as they are, the -DryRun
# that deletes nothing, and mod.ps1 carrying a failed run's exit code out rather than reporting an
# uninstall that did not finish as done.
#
# Same shape as tools\techdisc-reader-test.sh: "== N passed, M failed", exit code 1 on any failure.
# Nothing here touches a real game folder: every path is under a scratch folder in the temp dir.

[CmdletBinding()]
param([switch]$Keep)

$ErrorActionPreference = 'Stop'
$ToolsDir = $PSScriptRoot
$RepoDir = Split-Path -Parent $PSScriptRoot
. (Join-Path $ToolsDir 'dgm-paths.ps1')

$script:pass = 0
$script:fail = 0
$script:scratch = Join-Path ([System.IO.Path]::GetTempPath()) ('techdisc-uninstall-test-' + [Guid]::NewGuid().ToString('n'))

function Check {
    param([string]$Name, [bool]$Ok)
    if ($Ok) { $script:pass++; Write-Host "  ok   $Name" }
    else { $script:fail++; Write-Host "  FAIL $Name" }
}

# A game folder the lookup accepts: the exe and GameAssembly.dll. The shim is written as a small
# file carrying doorstop's own strings, which is what Get-DgmShimContent reads; the payload's real
# dll is checked against the same rule when one is staged.
function New-Game {
    param([string]$Dir)
    New-Item -ItemType Directory -Force -Path $Dir | Out-Null
    Set-Content -Path (Join-Path $Dir 'Disc Golf Masters.exe') -Value 'scratch' -Encoding ASCII
    Set-Content -Path (Join-Path $Dir 'GameAssembly.dll') -Value 'scratch' -Encoding ASCII
    $Dir
}

function DoorstopShimBytes {
    [System.Text.Encoding]::ASCII.GetBytes('PE stub Doorstop.Entrypoint:Start hands the process to doorstop.dll')
}

function Set-Shim {
    param([string]$GameDir, [bool]$Doorstop)
    $path = Join-Path $GameDir 'winhttp.dll'
    $bytes = if ($Doorstop) { DoorstopShimBytes }
             else { [System.Text.Encoding]::ASCII.GetBytes('PE stub the Windows winhttp library, no loader in it') }
    [System.IO.File]::WriteAllBytes($path, $bytes)
    $path
}

function Set-OurIni([string]$GameDir) {
    $path = Join-Path $GameDir 'doorstop_config.ini'
    Set-Content -Path $path -Value ($DgmDoorstopMarker + ' (scratch)' + "`r`n[General]`r`nenabled = true`r`n") -Encoding ASCII
    $path
}

function Set-ForeignIni([string]$GameDir) {
    $path = Join-Path $GameDir 'doorstop_config.ini'
    Set-Content -Path $path -Value ("[General]`r`nenabled = true`r`ntarget_assembly=X:\other\BepInEx\core\BepInEx.dll`r`n") -Encoding ASCII
    $path
}

# A repo-shaped scratch folder whose deploy folder holds this mod's plugin: that is the witness
# saying this mod was installed for this game once the ini that said so is gone. The scripts
# resolve a deploy folder as <RepoDir>\_sandbox\deploy-il2cpp, so a scratch RepoDir is what puts
# the witness where they look - and keeps a test run off the repo's real sandbox.
function New-Deploy([string]$Dir) {
    $plugins = Join-Path $Dir '_sandbox\deploy-il2cpp\BepInEx\plugins'
    New-Item -ItemType Directory -Force -Path $plugins | Out-Null
    Set-Content -Path (Join-Path $plugins 'TechDiscInput.Il2Cpp.dll') -Value 'scratch' -Encoding ASCII
    $Dir
}

function Hold([string]$Path) {
    [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite,
        [System.IO.FileShare]::None)
}

function Run-Uninstall {
    param([string]$GameDir, [string]$Repo, [string[]]$Extra = @())
    $a = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File',
           (Join-Path $ToolsDir 'uninstall-mod.ps1'), '-GameDir', $GameDir, '-RepoDir', $Repo)
    if ($Extra.Count -gt 0) { $a += $Extra }
    $out = & powershell.exe @a 2>&1 | Out-String
    @{ Code = $LASTEXITCODE; Out = $out }
}

function Run-Mod {
    param([string]$GameDir, [string]$Repo, [string]$Action)
    $out = & powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File  (Join-Path $ToolsDir 'mod.ps1') -Action $Action -GameDir $GameDir -RepoDir $Repo 2>&1 | Out-String
    @{ Code = $LASTEXITCODE; Out = $out }
}

try {
    New-Item -ItemType Directory -Force -Path $script:scratch | Out-Null

    # The deploy-folder witness every case below shares: a repo-shaped scratch folder holding this
    # mod's plugin, so the scripts resolve a deploy folder there rather than in the repo's own
    # sandbox, and a state that needs no witness gets a folder that holds nothing.
    $deploy = New-Deploy (Join-Path $script:scratch 'deploy')
    $noWitness = Join-Path $script:scratch 'empty-deploy'

    # ---- the ownership rule, as arithmetic -------------------------------------------------------

    Check 'an ini of ours claims the shim beside it'  ((Get-DgmShimClaim -IniPresent $true -IniIsOurs $true -ShimContent 'doorstop' -ModFilesSeen $false) -eq 'ours')
    Check 'an ini of ours beside the game''s own winhttp.dll claims the ini only'  ((Get-DgmShimClaim -IniPresent $true -IniIsOurs $true -ShimContent 'not-doorstop' -ModFilesSeen $true) -eq 'ours-ini-only')
    Check 'an ini of ours beside a held loader is still the installed pair'  ((Get-DgmShimClaim -IniPresent $true -IniIsOurs $true -ShimContent 'unreadable' -ModFilesSeen $false) -eq 'ours')
    Check 'an ini that is not ours claims nothing, whatever the shim looks like'  ((Get-DgmShimClaim -IniPresent $true -IniIsOurs $false -ShimContent 'doorstop' -ModFilesSeen $true) -eq 'not-ours')
    Check 'a doorstop loader with this mod''s files and no ini is the leftover uninstall may take'  ((Get-DgmShimClaim -IniPresent $false -IniIsOurs $false -ShimContent 'doorstop' -ModFilesSeen $true) -eq 'ours-leftover')
    Check 'a doorstop loader with nothing saying it came from this mod is nobody''s to delete'  ((Get-DgmShimClaim -IniPresent $false -IniIsOurs $false -ShimContent 'doorstop' -ModFilesSeen $false) -eq 'unknown')
    Check 'a winhttp.dll that is not a loader is not ours either'  ((Get-DgmShimClaim -IniPresent $false -IniIsOurs $false -ShimContent 'not-doorstop' -ModFilesSeen $true) -eq 'not-doorstop')
    # the file a process holds exclusively cannot be read, and that is the file uninstall will
    # fail to delete: it is still claimed, so the attempt happens and the failure gets named.
    Check 'a shim that cannot be read is still claimed when this mod''s files are here'  ((Get-DgmShimClaim -IniPresent $false -IniIsOurs $false -ShimContent 'unreadable' -ModFilesSeen $true) -eq 'ours-leftover')
    Check 'no shim is no claim'  ((Get-DgmShimClaim -IniPresent $false -IniIsOurs $false -ShimContent 'absent' -ModFilesSeen $true) -eq 'none')

    # ---- reading the shim ----------------------------------------------------------------------

    $readDir = New-Game (Join-Path $script:scratch 'read')
    Check 'a loader is told from its strings' ((Get-DgmShimContent (Set-Shim $readDir $true)) -eq 'doorstop')
    Check 'a plain winhttp library is not a loader' ((Get-DgmShimContent (Set-Shim $readDir $false)) -eq 'not-doorstop')
    Check 'no file is no content' ((Get-DgmShimContent (Join-Path $readDir 'nothing.dll')) -eq 'absent')
    $held = Hold (Set-Shim $readDir $true)
    try {
        Check 'a handle held exclusively reads as unreadable, not as absent'  ((Get-DgmShimContent (Join-Path $readDir 'winhttp.dll')) -eq 'unreadable')
    }
    finally { $held.Dispose() }

    $payload = Join-Path $RepoDir '_sandbox\installer-payload\mod\winhttp.dll'
    if (Test-Path $payload) {
        Check 'the shim this repo installs is told as a doorstop loader' ((Get-DgmShimContent $payload) -eq 'doorstop')
    }

    # ---- an install taken out whole -------------------------------------------------------------

    $game = New-Game (Join-Path $script:scratch 'installed')
    $ini = Set-OurIni $game
    $shim = Set-Shim $game $true
    $r = Run-Uninstall $game $deploy
    Check 'uninstalling an install exits 0' ($r.Code -eq 0)
    Check 'and both files are gone' ((-not (Test-Path $ini)) -and (-not (Test-Path $shim)))
    Check 'and it says the game starts as shipped' ($r.Out -match 'exactly as shipped')

    $r = Run-Uninstall $game $deploy
    Check 'uninstalling an empty folder exits 0' ($r.Code -eq 0)
    Check 'and says there is nothing of ours there' ($r.Out -match 'nothing of this mod')

    # ---- the half-uninstalled state the old script left -----------------------------------------

    # Exactly what the report describes: an uninstall that deleted the ini and could not delete
    # winhttp.dll. A second uninstall used to answer "no doorstop_config.ini - nothing to do".
    $game2 = New-Game (Join-Path $script:scratch 'leftover')
    $ini2 = Set-OurIni $game2
    $shim2 = Set-Shim $game2 $true
    Remove-Item $ini2 -Force
    $st2 = Get-DgmGameFolderState -GameDir $game2 -DeployDir (Join-Path $deploy '_sandbox\deploy-il2cpp')
    Check 'the leftover shim is read as this mod''s' ($st2.ShimLeftBehind)
    Check 'and it is not read as installed' (-not $st2.Installed)
    $r = Run-Uninstall $game2 $deploy
    Check 'uninstall takes a leftover shim out' ($r.Code -eq 0)
    Check 'and says the game folder is as shipped again'  (($r.Out -match 'exactly as shipped') -and (-not (Test-Path $shim2)))

    # ---- a file that will not delete ------------------------------------------------------------

    $game3 = New-Game (Join-Path $script:scratch 'locked')
    $ini3 = Set-OurIni $game3
    $shim3 = Set-Shim $game3 $true
    $lock = Hold $shim3
    try {
        $r = Run-Uninstall $game3 $deploy
        Check 'a shim that cannot be deleted fails the uninstall' ($r.Code -ne 0)
        Check 'and names the file it could not delete' ($r.Out -match 'could not delete')
        Check 'and says the mod is not fully uninstalled' ($r.Out -match 'NOT fully uninstalled')
        Check 'the shim is still there' (Test-Path $shim3)
        # the ini is the record that the leftover is this mod's: deleting it would leave the shim
        # with nothing saying whose it is, which is how the old script made the file permanent.
        Check 'the ini is kept so the leftover is still readable as this mod''s' (Test-Path $ini3)
        Check 'and it says to run uninstall again' ($r.Out -match 'uninstall again')
        # the state a panel has to show: still installed, not "uninstalled with a loader in it"
        $st3 = Get-DgmGameFolderState -GameDir $game3 -DeployDir (Join-Path $deploy '_sandbox\deploy-il2cpp')
        Check 'after a failed delete the folder still reads as installed' ($st3.Installed)
    }
    finally { $lock.Dispose() }

    # the report's second half: the game is closed now, and uninstalling again must finish.
    $r = Run-Uninstall $game3 $deploy
    Check 'uninstall again, with the file free, finishes' ($r.Code -eq 0)
    Check 'and takes both files out' ((-not (Test-Path $shim3)) -and (-not (Test-Path $ini3)))

    # ---- somebody else's mod framework ----------------------------------------------------------

    $game4 = New-Game (Join-Path $script:scratch 'foreign')
    $ini4 = Set-ForeignIni $game4
    $shim4 = Set-Shim $game4 $true
    $r = Run-Uninstall $game4 $deploy
    Check 'an ini that is not ours is left alone' ((Test-Path $ini4) -and ($r.Code -eq 0))
    Check 'and so is the loader beside it' (Test-Path $shim4)
    Check 'and it says they were left alone' ($r.Out -match 'not ours')

    # a loader with no ini and nothing of this mod's: left alone, and said out loud
    $game5 = New-Game (Join-Path $script:scratch 'unclaimed')
    $shim5 = Set-Shim $game5 $true
    $r = Run-Uninstall $game5 $noWitness
    Check 'a loader with no witness is left alone' ((Test-Path $shim5) -and ($r.Code -eq 0))
    Check 'and it says it was left alone and why' ($r.Out -match 'left alone')
    $r = Run-Uninstall $game5 $noWitness @('-Force')
    Check '-Force takes it out when the person says it is ours' ((-not (Test-Path $shim5)) -and ($r.Code -eq 0))
    Check 'and -Force says it was taken out' ($r.Out -match 'Force was given')

    # ---- -DryRun deletes nothing ----------------------------------------------------------------

    $game6 = New-Game (Join-Path $script:scratch 'dryrun')
    $ini6 = Set-OurIni $game6
    $shim6 = Set-Shim $game6 $true
    $r = Run-Uninstall $game6 $deploy @('-DryRun')
    Check '-DryRun exits 0' ($r.Code -eq 0)
    Check '-DryRun deletes nothing' ((Test-Path $ini6) -and (Test-Path $shim6))
    Check '-DryRun names both files'  (($r.Out -match 'would delete') -and ($r.Out -match 'winhttp.dll') -and ($r.Out -match 'doorstop_config.ini'))

    # ---- mod.ps1 says what its uninstall did -----------------------------------------------------

    $game7 = New-Game (Join-Path $script:scratch 'modcli')
    $ini7 = Set-OurIni $game7
    $shim7 = Set-Shim $game7 $true
    $lock7 = Hold $shim7
    try {
        $r = Run-Mod $game7 $deploy 'uninstall'
        Check 'mod.ps1 uninstall carries a failed delete out as a failed command' ($r.Code -ne 0)
        Check 'and says the mod is not fully uninstalled' ($r.Out -match 'NOT fully uninstalled')
        $r = Run-Mod $game7 $deploy 'status'
        Check 'and status still says it is installed, because both files are there' ($r.Out -match 'installed: yes')
    }
    finally { $lock7.Dispose() }

    $r = Run-Mod $game7 $deploy 'uninstall'
    Check 'mod.ps1 uninstall finishes once the file is free' ($r.Code -eq 0)
    Check 'and both files are gone' ((-not (Test-Path $shim7)) -and (-not (Test-Path $ini7)))
    $r = Run-Mod $game7 $deploy 'status'
    Check 'and status then says nothing is left'  (($r.Out -match 'installed: no') -and ($r.Out -notmatch 'still holds something'))

    # the state the report arrived with: a shim on its own. mod.cmd status used to answer
    # "installed: no" as though the folder were clean.
    $game8 = New-Game (Join-Path $script:scratch 'status-leftover')
    Set-OurIni $game8 | Out-Null
    $shim8 = Set-Shim $game8 $true
    Remove-Item (Join-Path $game8 'doorstop_config.ini') -Force
    $r = Run-Mod $game8 $deploy 'status'
    Check 'status names the loader the game folder still holds' ($r.Out -match 'winhttp.dll is still in the game folder')
    Check 'and says it is not back to as shipped' ($r.Out -match 'not back to as shipped')
    Check 'and points at the command that finishes it' ($r.Out -match 'takes that file out')
    $r = Run-Mod $game8 $deploy 'uninstall'
    Check 'and that command does take it out' (($r.Code -eq 0) -and (-not (Test-Path $shim8)))

    # ---- Steam put its own winhttp.dll back over the loader ------------------------------------

    # The state installer\README-installed.txt tells a person to expect after a verify or an update:
    # our ini, and a winhttp.dll that is the game's own library rather than our loader. The ini is
    # ours to remove; deleting a file Steam owns and owes is not an uninstall's business.
    $game9 = New-Game (Join-Path $script:scratch 'steam-restored')
    $ini9 = Set-OurIni $game9
    $lib9 = Set-Shim $game9 $false
    $st9 = Get-DgmGameFolderState -GameDir $game9 -DeployDir (Join-Path $deploy '_sandbox\deploy-il2cpp')
    Check 'a winhttp.dll that is not a loader is not read as our loader' (-not $st9.LoaderIsOurs)
    Check 'and that pair is not read as installed' (-not $st9.Installed)
    Check 'and the claim is our ini only' ($st9.ShimClaim -eq 'ours-ini-only')
    $r = Run-Uninstall $game9 $deploy
    Check 'uninstall takes our ini out' ((-not (Test-Path $ini9)) -and ($r.Code -eq 0))
    Check 'and leaves the game''s own winhttp.dll where it is' (Test-Path $lib9)
    Check 'and says that file is the game''s own' ($r.Out -match "game's own winhttp.dll")
    $r = Run-Uninstall $game9 $deploy
    Check 'uninstalling again finds nothing of ours left' (($r.Code -eq 0) -and ($r.Out -match 'nothing of this mod'))
    Check 'and still leaves the game''s own file' (Test-Path $lib9)

    $game10 = New-Game (Join-Path $script:scratch 'status-steam-restored')
    Set-OurIni $game10 | Out-Null
    $lib10 = Set-Shim $game10 $false
    $r = Run-Mod $game10 $deploy 'status'
    Check 'status says the winhttp.dll there is the game''s own' ($r.Out -match "game's own winhttp.dll")
    Check 'and that nothing loads' ($r.Out -match 'Nothing loads')
    Check 'and it is not said as installed' ($r.Out -match 'installed: no')
    $r = Run-Mod $game10 $deploy 'uninstall'
    Check 'mod.ps1 uninstall leaves that file too' (($r.Code -eq 0) -and (Test-Path $lib10))

    # ---- another mod loading through this mod's loader ------------------------------------------

    # Course Studio installs CustomCourseLoader into this mod's BepInEx when this mod put the
    # loader in the game first, and its courses and imported maps go under that folder. Status says
    # what shares the loader, and uninstall says that taking the loader out stops it loading while
    # leaving its files - nothing here deletes a mod it did not install.
    $deployShared = New-Deploy (Join-Path $script:scratch 'deploy-shared')
    $sharedPlugins = Join-Path $deployShared '_sandbox\deploy-il2cpp\BepInEx\plugins'
    $courseDir = Join-Path $sharedPlugins 'CustomCourseLoader\Courses'
    New-Item -ItemType Directory -Force -Path $courseDir | Out-Null
    Set-Content -Path (Join-Path $sharedPlugins 'CustomCourseLoader\CustomCourseLoader.dll') -Value 'scratch' -Encoding ASCII
    Set-Content -Path (Join-Path $courseDir 'hoodcorner.json') -Value 'scratch' -Encoding ASCII
    Set-Content -Path (Join-Path $sharedPlugins 'tuned-flight.cfg') -Value 'scratch' -Encoding ASCII
    $foreign = Get-DgmForeignPluginDlls (Join-Path $deployShared '_sandbox\deploy-il2cpp')
    Check "this mod's own plugin and its tuning files are not read as another mod's" `
        (@($foreign | Where-Object { $_.File -like 'TechDiscInput*' -or $_.File -like 'tuned-flight*' }).Count -eq 0)
    Check 'a plugin in a folder of its own is found' ((@($foreign).Count -eq 1) -and $foreign[0].InFolder)
    Check 'and it is named by the folder that holds its data' ((Format-DgmForeignPlugins $foreign) -eq 'CustomCourseLoader')

    $game11 = New-Game (Join-Path $script:scratch 'shared-loader')
    Set-OurIni $game11 | Out-Null
    Set-Shim $game11 $true | Out-Null
    $r = Run-Mod $game11 $deployShared 'status'
    Check 'status names the other plugin on this loader' ($r.Out -match 'other plugins on this loader: CustomCourseLoader')
    Check 'and says this mod''s uninstall stops it loading' ($r.Out -match 'takes the loader out and they stop')
    $r = Run-Uninstall $game11 $deployShared @('-DryRun')
    Check 'uninstall says another mod loads through this loader' ($r.Out -match 'another mod loads through this loader: CustomCourseLoader')
    Check 'and says its files are left where they are' ($r.Out -match 'nothing here touches them')
    $r = Run-Uninstall $game11 $deployShared
    Check 'uninstall exits 0 with another mod on the loader' ($r.Code -eq 0)
    Check 'and both game-folder files went' ((-not (Test-Path (Join-Path $game11 'winhttp.dll'))) -and
        (-not (Test-Path (Join-Path $game11 'doorstop_config.ini'))))
    Check 'and nothing of that mod was deleted' ((Test-Path (Join-Path $sharedPlugins 'CustomCourseLoader\CustomCourseLoader.dll')) -and
        (Test-Path (Join-Path $courseDir 'hoodcorner.json')))
    Check 'and it says the plugin there loads nothing now' ($r.Out -match 'nothing starts that loader')
    $r = Run-Uninstall $game11 $deployShared
    Check 'uninstalling again still names what sits in the deploy folder' (($r.Out -match 'nothing of this mod') -and
        ($r.Out -match 'CustomCourseLoader'))
}
finally {
    if (-not $Keep) {
        try { Remove-Item -LiteralPath $script:scratch -Recurse -Force -ErrorAction Stop } catch { }
    }
    else { Write-Host "scratch kept in $script:scratch" }
}

Write-Host ''
Write-Host "== $script:pass passed, $script:fail failed =="
if ($script:fail -gt 0) { exit 1 } else { exit 0 }
