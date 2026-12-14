# loader.ps1 - TechDiscMod's side of the shared Disc Golf Masters mod loader.
#
#   tools\loader.cmd status
#   tools\loader.cmd install   [-DeployDir <loader folder>] [-Dll <the plugin dll to put on it>]
#                              [-Config <this mod's config to place beside that loader>]
#                              [-ControlPanel <this mod's panel exe> -Setup <its setup program>]
#   tools\loader.cmd install-offered   put this mod back from the copy it left in the loader
#   tools\loader.cmd enable|disable        (this mod by default; -Mod <id> for the other one)
#   tools\loader.cmd uninstall [-DryRun]
#   tools\loader.cmd gui       install or refresh the Disc Golf Masters Mod Manager and its shortcut
#   tools\loader.cmd adopt
#   tools\loader.cmd audit     [-Dll <built dll>]
#   tools\loader.cmd sync
#
# The loader is the DiscGolfMasters_ModLoader repo, pinned under vendor\mod-loader: it owns the game
# folder's doorstop_config.ini and winhttp.dll, BepInEx's core and the .NET coreclr runtime, and the
# registry of mods installed on it. This script speaks to that registry for TechDiscMod's own record
# and for the other mod's enable/disable, so one mod never rewrites another's loader file.
#
# Exit codes are the loader's: 0 done or nothing to do, 1 an action failed, 2 the game is running,
# 3 no IL2CPP install or no loader, 4 refused (foreign ini, a link, protected data), 5 no registry,
# 6 that mod is not registered, 7 the interop audit failed.

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Verb,
    [string]$GameDir = '',
    [string]$DeployDir = '',
    [string]$RepoDir = '',
    [string]$Mod = 'techdiscmod',
    [string]$Dll = '',
    # This mod's config file, placed beside a loader that has none of ours yet. A setup program that
    # installs onto another mod's loader carries its config in its own folder and cannot copy it into
    # the loader's own folder with the setup's own file list: what a setup program copies is in its
    # uninstall log, and that uninstall would take the player's play token out with it. Here the file
    # is written by the loader's install, and recorded as a file this mod's uninstall keeps.
    [string]$Config = '',
    # The mod loader's manager and its command line. Both are pinned beside the library this script
    # runs from, so an install puts them at the loader root and gives the manager its Windows
    # shortcut: the player who installs this mod gets the window that lists both mods, without
    # installing the loader as a thing of its own. Pass -Gui '' to install without it.
    [string]$Gui = '',
    [string]$Cli = '',
    # This mod's own control panel, and the setup program a person ran. Both are recorded on the
    # loader so its manager can reach them: the panel by running the file named here, the setup by
    # naming it when this mod's copy under the loader is gone. Neither is read or written by the
    # manager - it only runs the panel, which is this mod's own program with its own settings in it.
    [string]$ControlPanel = '',
    [string]$Setup = '',
    [string[]]$ShortcutDir = @(),
    [switch]$NoDesktopShortcut,
    [switch]$SkipRecord,
    [switch]$DryRun,
    [switch]$Json
)

$ErrorActionPreference = 'Stop'
# the pinned library travels with this script; -RepoDir only says where the record file goes, which
# a fixture test points at a scratch folder so it never writes into a real checkout
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $RepoDir) { $RepoDir = $repoRoot }
$module = Join-Path $repoRoot 'vendor\mod-loader\ModLoader.ps1'
if (-not (Test-Path -LiteralPath $module -PathType Leaf)) {
    Write-Host 'vendor\mod-loader\ModLoader.ps1 is missing: pin it with tools\pin-loader.ps1 from the loader repo.'
    exit 1
}
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')
# dgm-paths.ps1 defines DgmPath, Find-DgmInstallDir and Get-DgmGameFolderState of its own, and the
# loader library defines the same names: the library is sourced last so the loader's answers are the
# ones this script uses.
. $module

# What this repo carries of the loader: the library above, its command line, and its manager. A
# -Gui '' says install without the window; a pinned file that is not there says the same, and the
# install still installs.
$pinnedGui = Join-Path $repoRoot 'vendor\mod-loader\DiscGolfMastersModManager.exe'
$pinnedCli = Join-Path $repoRoot 'vendor\mod-loader\loader-cli.ps1'
if (-not $PSBoundParameters.ContainsKey('Gui')) {
    $Gui = if (Test-Path -LiteralPath $pinnedGui -PathType Leaf) { $pinnedGui } else { '' }
}
if (-not $PSBoundParameters.ContainsKey('Cli')) {
    $Cli = if (Test-Path -LiteralPath $pinnedCli -PathType Leaf) { $pinnedCli } else { '' }
}

# -ShortcutDir arrives as one joined string when loader.cmd hands it through cmd.exe: the folders the
# mod loader's manager shortcut goes into. Nothing named here means the loader's own Windows folders.
$ShortcutDir = @($ShortcutDir | ForEach-Object {
    if ($_) { $_ -split '[;,]' | ForEach-Object { $_.Trim() } }
} | Where-Object { $_ })

$modId = 'techdiscmod'
$modName = 'TechDiscMod'
$pluginDllName = 'TechDiscInput.Il2Cpp.dll'

function Read-FirstLine([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return '' }
    (Get-Content -LiteralPath $Path -Raw -ErrorAction SilentlyContinue) -split "`r?`n" |
        ForEach-Object { $_.Trim() } | Where-Object { $_ } | Select-Object -First 1
}

function Resolve-GameDir([string]$Chosen) {
    try {
        $dir = Find-DgmInstallDir -Chosen $Chosen -RecordFiles @((Join-Path $RepoDir '.techdisc-game-dir.txt')) `
            -FromDir $RepoDir
    } catch {
        Write-Host $_.Exception.Message
        exit 3
    }
    if (-not $dir) {
        $dir = Find-DgmInstallDir -Chosen $Chosen
        if (-not $dir) { Write-Host "no Disc Golf Masters install found: pass -GameDir <folder with Disc Golf Masters.exe and GameAssembly.dll>"; exit 3 }
    }
    $state = Get-DgmGameFolderState -GameDir $dir
    if ($state.IniOwnership -eq 'foreign') {
        Write-Host "$(DgmPath $dir 'doorstop_config.ini') carries a marker the loader does not know, so it belongs to another mod framework. Nothing was changed."
        exit 4
    }
    return $dir
}

function Resolve-LoaderRoot([string]$Game, [string]$Requested) {
    # loader-repo.txt names the loader repo's checkout, not this game's loader folder, so it is not
    # read here: the ini in the game folder is what says where the loader is.
    $resolved = Resolve-DgmLoaderRoot -GameDir $Game -Requested $Requested
    if (-not $resolved) {
        $deploy = Resolve-DgmDeployDir -GameDir $Game -RepoDir $RepoDir
        $resolved = $deploy
    }
    return [System.IO.Path]::GetFullPath($resolved.TrimEnd('\'))
}

function Show-Actions($Result) {
    # 'kept' is said after the actions, with the reason the caller gives it, so printing it here as
    # well said the same file twice and a person reading an uninstall could not tell how many files
    # actually stayed.
    foreach ($a in @(@($Result.Actions) | Where-Object { $_.Action -ne 'kept' })) {
        Write-Host ('  {0,-10} {1}{2}' -f $a.Action, $a.Path, $(if ($a.Reason) { " ($($a.Reason))" } else { '' }))
    }
}

function Show-Status([string]$Game, [string]$Root) {
    $status = Get-DgmLoaderStatus -GameDir $Game -LoaderRoot $Root
    if ($Json) { ConvertTo-Json $status -Depth 6; return }
    Write-Host "game folder    : $($status.GameDir)"
    Write-Host "loader root    : $($status.LoaderRoot)"
    Write-Host "loader usable  : $($status.LoaderUsable)"
    Write-Host "ini ownership  : $($status.IniOwnership)$(if ($status.IniMarker) { " - $($status.IniMarker)" } else { '' })"
    Write-Host "loader adopted : $($status.Adopted)"
    Write-Host "brought in by  : $($status.LoaderOwner)"
    Write-Host "plugin folder  : $($status.PluginDir)"
    Write-Host "mods on this loader:"
    if (@($status.Mods).Count -eq 0) {
        Write-Host '  none registered - tools\loader.cmd adopt reads the plugin folder and registers what is here,'
        Write-Host '  or tools\loader.cmd install registers this mod.'
    }
    foreach ($m in @($status.Mods)) {
        Write-Host ('  {0,-14} {1,-22} {2,-9} v{3,-9} {4}' -f $m.Id, $m.Name,
                    $(if ($m.Enabled) { 'enabled' } else { 'disabled' }), $m.Version, $m.Plugin)
        if ($m.OnDisk -ne 'present') { Write-Host ("                   (on disk: {0})" -f $m.OnDisk) }
    }
    $gui = Get-DgmLoaderGui -LoaderRoot $Root
    Write-Host ("mod manager    : {0}  {1}" -f $gui.OnDisk, $gui.Exe)
    if (@($gui.Shortcuts).Count -gt 0) {
        Write-Host ('  its shortcut : ' + (@($gui.Shortcuts) -join ', '))
    } else {
        Write-Host '  its shortcut : none - tools\loader.cmd gui writes one'
    }
    $others = @($status.Unrecorded | ForEach-Object { $_.Name })
    Write-Host ('plugins here with no loader record: {0}' -f $(if (@($others).Count) { $others -join ', ' } else { 'none' }))
    Write-Host "the game is running: $($status.GameRunning)"
}

switch ($Verb.ToLowerInvariant()) {
    'path' {
        $game = Resolve-GameDir $GameDir
        Write-Host (Resolve-LoaderRoot $game $DeployDir)
        exit 0
    }

    'status' {
        $game = Resolve-GameDir $GameDir
        Show-Status $game (Resolve-LoaderRoot $game $DeployDir)
        exit 0
    }

    'mods' {
        $game = Resolve-GameDir $GameDir
        $root = Resolve-LoaderRoot $game $DeployDir
        $registry = Get-DgmModRegistry $root
        if (-not $registry) { Write-Host "no mod registry in $root"; exit 5 }
        foreach ($m in @(Get-DgmRegistryMods $registry)) {
            Write-Host ('{0}  {1}  v{2}  {3}' -f $m['id'], $m['name'], $m['version'], $m['pluginPath'])
        }
        exit 0
    }

    'install' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you install.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        $pluginDir = DgmPath $root 'BepInEx\plugins'
        $targetDll = DgmPath $pluginDir $pluginDllName
        $configPath = DgmPath $root 'BepInEx\config\com.techdisc.input.cfg'
        $builtDll = Join-Path $RepoDir "bin\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.dll"
        # -Dll is the dll to put on this loader, named rather than guessed: a setup program that
        # installs onto a loader another mod brought carries its plugin in its own folder, where it
        # is not yet in the loader's plugin folder, and nothing else says which dll this install is.
        $sourceDll = if ($Dll -and (Test-Path -LiteralPath $Dll -PathType Leaf)) { (Resolve-Path -LiteralPath $Dll).Path }
                     elseif (Test-Path -LiteralPath $targetDll -PathType Leaf) { $targetDll }
                     elseif (Test-Path -LiteralPath $builtDll -PathType Leaf) { $builtDll } else { '' }
        if (-not $sourceDll) {
            Write-Host "nothing to install: build with tools\build-deploy-il2cpp.ps1, pass -Dll <the plugin dll>, or pass -DeployDir <folder holding $pluginDllName>."
            exit 1
        }
        if ($DryRun) {
            Write-Host "would bring the loader at $root and install $targetDll; the other mod on that loader keeps its own files."
            if ($Gui) {
                Write-Host ("would install the mod loader's manager at {0}, with its shortcut {1}" -f `
                    (Get-DgmGuiExePath $root), $(if (@($ShortcutDir).Count) { (@($ShortcutDir) -join ', ') } else { 'in the Windows Start Menu and on the Desktop' }))
            }
            if ($Config) {
                Write-Host ("would place this mod's config at {0} unless that loader already has one" -f $configPath)
            }
            exit 0
        }
        # The loader's files come from the payload this script was pointed at: -DeployDir is either
        # the loader folder itself or a staged payload beside it. Whichever mod installs first is the
        # one that brings them; a mod installing onto a loader that is already here copies nothing,
        # and tools\install-mod.ps1 - and the setup program - is the full install that stages them.
        $loaderSource = if (Test-DgmLoaderRoot $root) {
            if ($root -ne $DeployDir -and (Test-DgmLoaderRoot $DeployDir)) { $DeployDir } else { '' }
        } elseif (Test-DgmLoaderRoot $DeployDir) {
            $DeployDir
        } else {
            ''
        }
        $loaderResult = Install-DgmLoader -GameDir $game -LoaderRoot $root -SourceDir $loaderSource `
            -BroughtInBy $modName -ModulePath $module -CliPath $Cli -GuiPath $Gui `
            -ShortcutDirs $ShortcutDir -NoDesktop:$NoDesktopShortcut
        Show-Actions $loaderResult
        if ($sourceDll -ne $targetDll) {
            New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
            Copy-Item -LiteralPath $sourceDll -Destination $targetDll -Force
        }
        $configPath = DgmPath $root 'BepInEx\config\com.techdisc.input.cfg'
        # The player's own switch file, laid down only where the loader has none of ours: a config that
        # is already there holds a play token somebody pasted, and a second mod arriving does not
        # rewrite it. The record below names this path in `keep`, so this mod's uninstall leaves it for
        # the next install to come back to.
        if ($Config) {
            if (-not (Test-Path -LiteralPath $Config -PathType Leaf)) {
                Write-Host "no config to place at $Config"; exit 1
            }
            if (Test-Path -LiteralPath $configPath -PathType Leaf) {
                Write-Host ('  {0,-10} {1}' -f 'kept', $configPath)
            } else {
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $configPath) | Out-Null
                Copy-Item -LiteralPath $Config -Destination $configPath -Force
                Write-Host ('  {0,-10} {1}' -f 'config', $configPath)
            }
        }
        $modVersion = Read-FirstLine (Join-Path $RepoDir 'mod-version.txt')
        if (-not $modVersion) { $modVersion = [string](Get-Item -LiteralPath $targetDll).VersionInfo.FileVersion }
        $recordResult = Register-DgmMod -GameDir $game -LoaderRoot $root -ModId $modId -Name $modName `
            -Version $modVersion -PluginPath $targetDll `
            -Files @($targetDll) -Keep @($configPath, (DgmPath $root 'BepInEx\LogOutput.log')) `
            -Installer 'TechDiscMod install-mod.ps1' -RecordFile (Join-Path $RepoDir '.techdisc-game-dir.txt') `
            -ControlPanel $ControlPanel
        Write-Host ('  {0,-10} {1} v{2}' -f 'registered', $recordResult.Mod['id'], $recordResult.Mod['version'])
        Write-Host ('  {0,-10} {1}' -f $recordResult.Write['Action'], $recordResult.Write['Path'])
        # What this mod leaves in the loader: a copy of its own dll, where it goes, and the names of
        # this mod's panel and setup program. The manager installs from that copy later - a mod that
        # was uninstalled has no folder of its own to install from, and the manager is the loader's,
        # which stays. It is recorded here rather than copied by the setup, because only this install
        # knows which dll it put down and where.
        $offer = Set-DgmModOffer -LoaderRoot $root -ModId $modId -Name $modName -Version $modVersion `
            -Payload @($sourceDll) -PayloadDest @((DgmPath 'BepInEx\plugins' $pluginDllName)) `
            -PluginDest (DgmPath 'BepInEx\plugins' $pluginDllName) `
            -Keep @($configPath, (DgmPath $root 'BepInEx\LogOutput.log')) `
            -ControlPanel $ControlPanel -Setup $Setup `
            -RecordFile (Join-Path $RepoDir '.techdisc-game-dir.txt')
        foreach ($offerAction in @($offer.Actions)) {
            Write-Host ('  {0,-10} {1}' -f $offerAction.Action, $offerAction.Path)
        }
        # The manager is the loader's file, so it is recorded with the loader, not with this mod: a
        # mod's uninstall leaves it for the other mod, and the loader's removal - the last mod's
        # uninstall - takes it and its shortcut out. The registry is read back from the file rather
        # than taken from the record above: the offer written there lives in the file, and writing an
        # older copy over it would drop the copy the manager installs this mod from.
        $nowRegistry = Get-DgmModRegistry $root
        if (-not $nowRegistry) { $nowRegistry = $recordResult.Registry }
        if ($nowRegistry) {
            Set-DgmLoaderGuiRecord -LoaderRoot $root -Registry $nowRegistry `
                -Exe $loaderResult.Gui.Exe -Shortcuts @($loaderResult.Gui.Shortcuts) | Out-Null
        }
        if (-not $SkipRecord) {
            Set-Content -LiteralPath (Join-Path $RepoDir '.techdisc-game-dir.txt') -Value $game -Encoding ASCII
        }
        # The switch is the player's and it survives an update: a dll copied over a mod that is
        # switched off ends up renamed aside, and one file is left rather than a dll beside its own
        # renamed copy. The loader's library decides this, so this mod and the other one agree.
        foreach ($switchAction in @(Sync-DgmPluginSwitch -LoaderRoot $root -ModId $modId -PluginPath $targetDll)) {
            Write-Host ('  {0,-10} {1}' -f $switchAction.Action, $(if ($switchAction.From) { "$($switchAction.From) -> $($switchAction.To)" } else { $switchAction.Path }))
        }
        $audit = Join-Path $PSScriptRoot 'interop-audit.ps1'
        $auditDll = if (Test-Path -LiteralPath $targetDll) { $targetDll }
                    elseif (Test-Path -LiteralPath ($targetDll + '.disabled')) { $targetDll + '.disabled' }
                    else { $targetDll }
        if (Test-Path -LiteralPath $audit -PathType Leaf) {
            & $audit -Dll $auditDll -LoaderRoot $root -Quiet | Out-Host
            if ($LASTEXITCODE -eq 7) {
                Write-Host 'This build asks the installed game for a member its interop does not answer. Do not start the game with it installed.'
                exit 7
            }
        }
        Show-Status $game $root
        exit 0
    }

    'install-offered' {
        # Put this mod back from the copy it left in the loader - the manager's Install button, from
        # the command line. No build, no repo and no setup program: a mod that was uninstalled has no
        # folder of its own to install from, and what it left is the loader's.
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you install.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        try {
            $result = Install-DgmOfferedMod -LoaderRoot $root -ModId $Mod -GameDir $game -DryRun:$DryRun
        } catch {
            Write-Host $_.Exception.Message
            exit 1
        }
        foreach ($a in @($result.Actions)) {
            Write-Host ('  {0,-16} {1}' -f $(if ($DryRun) { 'would ' + $a.Action } else { $a.Action }), $a.Path)
        }
        if (@($result.Failed).Count -gt 0) {
            Write-Host ('  {0,-10} {1}' -f 'failed', (@($result.Failed) -join ', '))
            exit 1
        }
        Write-Host ('  {0,-10} {1} v{2}' -f 'installed', $result.ModId, $(if ($result.Name) { $result.Name } else { '' }))
        Show-Status $game $root
        exit 0
    }

    'enable' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you switch a mod.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        if (-not (Test-Path -LiteralPath (Get-DgmRegistryPath $root) -PathType Leaf)) {
            Write-Host "no mod registry at $root"; exit 5
        }
        if (-not (Get-DgmRegistryMod (Get-DgmModRegistry $root) $Mod)) { Write-Host "no mod '$Mod' is registered in $root"; exit 6 }
        Show-Actions (Set-DgmModEnabled -LoaderRoot $root -ModId $Mod -Enabled $true -DryRun:$DryRun)
        Show-Status $game $root
        exit 0
    }

    'disable' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you switch a mod.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        if (-not (Test-Path -LiteralPath (Get-DgmRegistryPath $root) -PathType Leaf)) {
            Write-Host "no mod registry at $root"; exit 5
        }
        if (-not (Get-DgmRegistryMod (Get-DgmModRegistry $root) $Mod)) { Write-Host "no mod '$Mod' is registered in $root"; exit 6 }
        Show-Actions (Set-DgmModEnabled -LoaderRoot $root -ModId $Mod -Enabled $false -DryRun:$DryRun)
        Show-Status $game $root
        exit 0
    }

    'uninstall' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you uninstall.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        if (-not (Test-Path -LiteralPath (Get-DgmRegistryPath $root) -PathType Leaf)) {
            Write-Host "no mod registry at ${root}: tools\uninstall-mod.ps1 still removes this mod's own files"; exit 5
        }
        if (-not (Get-DgmRegistryMod (Get-DgmModRegistry $root) $Mod)) { Write-Host "no mod '$Mod' is registered in $root"; exit 6 }
        # Read before the removal: a real uninstall unregisters the mod, and the record is gone by
        # the time the answer is printed - reading it afterwards would either throw or describe the
        # wrong run.
        $record = Get-DgmRegistryMod (Get-DgmModRegistry $root) $Mod
        $keepList = @($(if ($record.Contains('keep')) { @($record['keep']) } else { @() }))
        $result = Remove-DgmModInstall -LoaderRoot $root -ModId $Mod -GameDir $game -DryRun:$DryRun
        Show-Actions $result
        foreach ($k in @($result.Kept)) { Write-Host ('  kept       {0}{1}' -f $k.Path, $(if ($k.Reason) { " ($($k.Reason))" } else { '' })) }
        # The record's own keep list, said as what it is: paths this mod's uninstall was told to
        # leave. A path that is gone already is not named, because saying it stayed would be a story
        # about a file that is not there.
        $stayed = @(@($keepList) | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
        if (@($stayed).Count -gt 0) {
            Write-Host ('  its record says these are not this mod''s files: ' + ($stayed -join '; '))
        }
        # What the loader itself would be afterwards, told the same way whether this is a dry run
        # or the real thing: the loader's own answer is the list of mods still registered on it and
        # the plugin dlls still in its folder, so a dry run cannot promise a loader the real run
        # then takes away.
        $loader = $result.Loader
        # Where-Object on each list: a loader that went answers nothing at all, and @($null) counts
        # as one item with no name - which would both miscount what remains and bind a null to a path.
        $modsLeft = @(@($loader.Mods) | Where-Object { $_ })
        $dllsLeft = @(@($loader.Dlls) | Where-Object { $_ })
        $holds = @(
            $(if ($modsLeft.Count -gt 0) { 'still registered: ' + ($modsLeft -join ', ') } else { '' }),
            $(if ($dllsLeft.Count -gt 0) {
                  'still a plugin dll here: ' + (@($dllsLeft | ForEach-Object { Split-Path -Leaf $_ }) -join ', ')
               } else { '' })
        ) | Where-Object { $_ }
        if ($DryRun) {
            if ($loader.Removed) {
                Write-Host 'loader after this: it would go - this mod is the last registered mod and the last plugin dll on this loader'
            } else {
                Write-Host ('loader after this: it would stay - ' + ($holds -join '; '))
            }
        } else {
            if ($loader.Removed) {
                Write-Host 'loader after this: gone - this mod was the last registered mod and the last plugin dll on this loader'
            } else {
                Write-Host ('loader after this: still there - ' + ($holds -join '; '))
            }
        }
        exit 0
    }

    'gui' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; close it before you install the mod loader manager.'; exit 2 }
        $root = Resolve-LoaderRoot $game $DeployDir
        if (-not (Test-DgmLoaderRoot $root)) {
            Write-Host "no mod loader at ${root}: install this mod first - it brings the loader, and the manager comes with it."
            exit 3
        }
        $guiResult = Install-DgmLoaderGui -LoaderRoot $root -GuiPath $Gui -ShortcutDirs $ShortcutDir `
            -NoDesktop:$NoDesktopShortcut -DryRun:$DryRun
        foreach ($a in @($guiResult.Actions)) {
            Write-Host ('  {0,-16} {1}' -f $(if ($DryRun) { 'would ' + $a.Action } else { $a.Action }), $a.Path)
        }
        $registry = Get-DgmModRegistry $root
        if ($registry) {
            Set-DgmLoaderGuiRecord -LoaderRoot $root -Registry $registry -Exe $guiResult.Exe `
                -Shortcuts @($guiResult.Shortcuts) -DryRun:$DryRun | Out-Null
        }
        Show-Status $game $root
        exit 0
    }

    'adopt' {
        $game = Resolve-GameDir $GameDir
        if (Test-DgmGameRunning) { Write-Host 'Disc Golf Masters is running; the loader cannot be rewritten under it.'; exit 2 }
        $result = Initialize-DgmLoaderAdoption -GameDir $game -LoaderRoot $DeployDir -BroughtInBy $modName `
            -DryRun:$DryRun
        Show-Actions $result
        Show-Status $game (Resolve-LoaderRoot $game $DeployDir)
        exit 0
    }

    'audit' {
        $audit = Join-Path $PSScriptRoot 'interop-audit.ps1'
        $args = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $audit)
        if ($Dll) { $args += @('-Dll', $Dll) }
        if ($DeployDir) { $args += @('-LoaderRoot', $DeployDir) }
        $args += @('-RepoDir', $repoRoot)
        & powershell.exe @args
        exit $LASTEXITCODE
    }

    'sync' {
        $check = Join-Path $repoRoot 'vendor\mod-loader\check-loader-sync.ps1'
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $check -RepoDir $repoRoot
        exit $LASTEXITCODE
    }

    default {
        Write-Host "unknown verb '$Verb': use path, status, mods, install, gui, enable, disable, uninstall, adopt, audit or sync"
        exit 1
    }
}
