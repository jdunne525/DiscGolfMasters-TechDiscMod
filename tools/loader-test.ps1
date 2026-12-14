# loader-test.ps1 - TechDiscMod's fixture checks for the shared mod loader.
#
#   tools\loader-test.cmd
#
# A scratch game folder and a scratch deploy folder stand in for the machine, so the loader's
# promises can be checked without touching anyone's real game: this mod installs first and brings
# the loader, Course Studio installs second onto that loader and adds only its own plugin, each mod
# enables, disables and uninstalls on its own, the loader survives until the last mod is gone, the
# game folder's ini always carries enabled = true and ignore_disable_switch = true, an ini from
# another framework is refused, an install made the old way - this repo's own marker, written before
# the loader repo existed - is adopted, and the other mod's courses and imported maps are never
# deleted. The verbs installer\techdisc-mod.iss runs are checked here too, including the case where
# the game already answers with a loader the other mod brought: this mod's dll goes onto that loader
# and the game's ini is left as that loader wrote it. The pinned loader library must still match the
# loader repo, and the interop audit must fail a plugin that asks for a member this build does not
# answer.
#
# Prints "== N passed, M failed ==" and exits 1 on any failure. Nobody's real game folder is touched.

[CmdletBinding()]
param(
    [string]$Scratch = '',
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$script:pass = 0
$script:fail = 0

function Say([string]$Text) { Write-Host $Text }
function Check {
    param([string]$Name, $Ok)
    $isOk = if ($Ok -is [bool]) { $Ok } elseif ($Ok -eq $null) { $false }
           elseif ($Ok -is [string]) { $Ok.Length -gt 0 } else { [bool]$Ok }
    if ($isOk) { $script:pass++; Say "  ok   $Name" } else { $script:fail++; Say "  FAIL $Name" }
}

function Read-Text([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { return '' }
    [System.IO.File]::ReadAllText($Path)
}

function Write-File([string]$Path, [string]$Text) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path) | Out-Null
    Set-Content -LiteralPath $Path -Value $Text -Encoding ASCII
}

function New-GameFolder([string]$Dir) {
    Write-File (Join-Path $Dir 'Disc Golf Masters.exe') 'scratch'
    Write-File (Join-Path $Dir 'GameAssembly.dll') 'scratch'
    $Dir
}

# A deploy folder shaped like tools\build-deploy-il2cpp.ps1's output: BepInEx's IL2CPP core, the
# bundled coreclr runtime, doorstop's shim, and this mod's plugin.
function New-DeployFolder([string]$Dir) {
    Write-File (Join-Path $Dir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') 'core'
    Write-File (Join-Path $Dir 'BepInEx\core\0Harmony.dll') 'harmony'
    Write-File (Join-Path $Dir 'dotnet\coreclr.dll') 'runtime'
    Write-File (Join-Path $Dir 'dotnet\System.Private.CoreLib.dll') 'corlib'
    Write-File (Join-Path $Dir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') 'techdisc'
    [System.IO.File]::WriteAllBytes((Join-Path $Dir 'winhttp.dll'),
        [System.Text.Encoding]::ASCII.GetBytes('PE stub Doorstop.Entrypoint:Start hands the process to doorstop.dll'))
    $Dir
}

function Run-Loader {
    param([string[]]$Arguments)
    $cli = Join-Path $PSScriptRoot 'loader.ps1'
    $out = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $cli @Arguments 2>&1 |
        ForEach-Object { "$_" }) -join "`n"
    [pscustomobject]@{ Text = $out; Code = $LASTEXITCODE }
}

$scratch = if ($Scratch) { $Scratch } else { Join-Path ([IO.Path]::GetTempPath()) ('DgmLoaderFixtures-' + [guid]::NewGuid().ToString('N')) }
# Where the mod loader's manager shortcut goes in these fixtures. A real Start Menu and a real
# Desktop are never written to: the loader records what it wrote here, and its removal finds it.
$shellDir = Join-Path $scratch 'shell'
$shellDryDir = Join-Path $scratch 'shell-dry'
$guiShortcutName = 'Disc Golf Masters Mod Manager.lnk'

function Get-BinaryHash([string]$Path) {
    # Get-FileHash is not present on every Windows PowerShell, and a built exe is bytes rather than
    # text, so the digest is taken from the bytes.
    $digest = [System.Security.Cryptography.SHA256]::Create().ComputeHash(
        [System.IO.File]::ReadAllBytes($Path))
    $hex = New-Object System.Text.StringBuilder
    foreach ($b in $digest) { [void]$hex.Append($b.ToString('x2')) }
    return $hex.ToString()
}
New-Item -ItemType Directory -Force -Path $scratch | Out-Null
$module = Join-Path $repoRoot 'vendor\mod-loader\ModLoader.ps1'
. $module

Say 'TechDiscMod loader fixtures'

Say '- the pinned loader library and this repo''s tools read as PowerShell'
foreach ($file in @('vendor\mod-loader\ModLoader.ps1', 'vendor\mod-loader\InteropAudit.ps1',
                    'vendor\mod-loader\check-loader-sync.ps1', 'tools\loader.ps1',
                    'tools\interop-audit.ps1', 'tools\loader-test.ps1', 'tools\install-mod.ps1',
                    'tools\uninstall-mod.ps1', 'tools\mod.ps1')) {
    $path = Join-Path $repoRoot $file
    $tokens = $null; $errors = $null
    [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors) | Out-Null
    Check "and $file parses" (@($errors).Count -eq 0)
    if (@($errors).Count -gt 0) { Say ("       {0}" -f $errors[0].Message) }
}

Say '- the pinned loader library is the loader repo''s current file'
$sync = Run-Loader @('-Verb', 'sync')
Check 'and the sync check passes' ($sync.Code -eq 0)
Check 'and it counted its checks' ($sync.Text -match '== \d+ passed, 0 failed ==')

# ---------------------------------------------------------------- TechDiscMod first
Say '- TechDiscMod installs onto a game with no loader, and brings the loader with it'
$game = New-GameFolder (Join-Path $scratch 'order\game')
$deploy = New-DeployFolder (Join-Path $scratch 'order\deploy')
$ini = Join-Path $game 'doorstop_config.ini'
$oursDll = Join-Path $deploy 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'
# This mod's own panel and setup program, as a player's machine has them: the panel the setup put
# beside itself, and the setup file they downloaded. This repo's tools record both so the loader's
# manager can run the panel and name the setup; neither file is read by the manager.
$panelExe = Join-Path $scratch 'installed\TechDiscModGui.exe'
$setupExe = Join-Path $scratch 'TechDiscMod-Setup.exe'
Write-File $panelExe 'panel'
Write-File $setupExe 'setup'

$run = Run-Loader @('-Verb', 'install', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord', '-ShortcutDir', $shellDir, '-ControlPanel', $panelExe, '-Setup', $setupExe)
$iniText = Read-Text $ini
Check 'and the install reported success' ($run.Code -eq 0)
Check 'and the game folder got a doorstop configuration' (Test-Path -LiteralPath $ini -PathType Leaf)
Check 'and it carries the loader marker' ($iniText -match [regex]::Escape($LoaderMarker))
Check 'and it says enabled = true' ($iniText -match '(?m)^enabled\s*=\s*true\s*$')
Check 'and it says ignore_disable_switch = true' ($iniText -match '(?m)^ignore_disable_switch\s*=\s*true\s*$')
Check 'and the shim is in the game folder' (Test-Path -LiteralPath (Join-Path $game 'winhttp.dll') -PathType Leaf)
Check 'and the plugin loads from the deploy folder' ($iniText -match [regex]::Escape((Join-Path $deploy 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')))
Check 'and the registry records TechDiscMod' (@(Get-DgmRegistryMods (Get-DgmModRegistry $deploy) | ForEach-Object { $_['id'] }) -contains 'techdiscmod')
$offer = Get-DgmModOffer (Get-DgmModRegistry $deploy) 'techdiscmod'
Check 'and this mod left a copy of itself in the loader, which the manager installs from' `
    (Test-Path -LiteralPath (DgmPath $deploy 'mods\techdiscmod\TechDiscInput.Il2Cpp.dll') -PathType Leaf)
Check 'and the offer says where that copy goes' `
    ($offer['pluginDest'] -eq (DgmPath 'BepInEx\plugins' 'TechDiscInput.Il2Cpp.dll'))
Check 'and it names this mod''s own control panel, which the manager only runs' `
    ($offer['controlPanel'] -eq $panelExe)
Check 'and it names the setup program this install came from' ($offer['setup'] -eq $setupExe)
Check 'and the mod''s own record carries the panel too, for the manager''s button' `
    ((Get-DgmRegistryMod (Get-DgmModRegistry $deploy) 'techdiscmod')['controlPanel'] -eq $panelExe)

# ---------------------------------------------------------------- the loader's manager
Say '- the install brings the mod loader''s manager and gives it a shortcut of its own'
Check 'and the manager is installed at the loader' (Test-Path -LiteralPath (Get-DgmGuiExePath $deploy) -PathType Leaf)
Check 'and the loader''s own command line is installed beside it' (Test-Path -LiteralPath (Get-DgmCliPath $deploy) -PathType Leaf)
Check 'and the manager is the copy this repo pinned' `
    ((Get-BinaryHash (Join-Path $repoRoot 'vendor\mod-loader\DiscGolfMastersModManager.exe')) -eq
     (Get-BinaryHash (Get-DgmGuiExePath $deploy)))
$lnk = Join-Path $shellDir $guiShortcutName
Check 'and it has a Windows shortcut' (Test-Path -LiteralPath $lnk -PathType Leaf)
$lnkTarget = if (Test-Path -LiteralPath $lnk -PathType Leaf) {
    (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath
} else { '' }
Check 'and that shortcut opens the manager at the loader' ($lnkTarget -eq (Get-DgmGuiExePath $deploy))
Check 'and the registry records the manager with the loader, not with this mod' `
    ((Get-DgmModRegistry $deploy)['guiPath'] -eq (Get-DgmGuiExePath $deploy))
Check 'and it records the shortcut, so a removal finds it' `
    ((Get-DgmModRegistry $deploy)['guiShortcuts'] -contains $lnk)
$statusText = (Run-Loader @('-Verb', 'status', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')).Text
Check 'and status names the manager a player can open' ($statusText -match 'mod manager')
Check 'and status names its shortcut' ($statusText -match 'its shortcut')
# Nothing handed over to install: the library settles what is already there rather than writing a
# second copy, and says which it did. An empty -Gui through the command line is not testable here -
# cmd.exe drops an empty argument - so this is asked of the loader's own function.
$guiAgain = Install-DgmLoaderGui -LoaderRoot $deploy -ShortcutDirs @($shellDir)
Check 'and the manager is reported as already there' `
    (@(@($guiAgain.Actions) | Where-Object { $_.Action -eq 'loader-gui-present' }).Count -eq 1)
Check 'and nothing was written twice' `
    ((@(@($guiAgain.Actions) | Where-Object { $_.Action -eq 'wrote-shortcut' }).Count -eq 0) -and
     (Test-Path -LiteralPath $lnk -PathType Leaf))
$run = Run-Loader @('-Verb', 'gui', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord', '-ShortcutDir', $shellDir)
Check 'and the manager verb refreshes the manager it was handed' `
    (($run.Code -eq 0) -and ($run.Text -match 'copy-loader-gui'))
Check 'and a refresh leaves one shortcut, not a second one' `
    (@(Get-ChildItem -LiteralPath $shellDir -File).Count -eq 1)

# ---------------------------------------------------------------- Course Studio second
Say '- Course Studio installs onto that loader and adds only its own plugin'
$courseDll = Join-Path $deploy 'BepInEx\plugins\CustomCourseLoader\CustomCourseLoader.dll'
$coursesDir = Join-Path $deploy 'BepInEx\plugins\CustomCourseLoader\Courses'
$mapsDir = Join-Path $deploy 'BepInEx\plugins\CustomCourseLoader\Maps'
Write-File $courseDll 'plugin'
Write-File (Join-Path $coursesDir 'HoodCornerDGC.json') 'imported course'
Write-File (Join-Path $mapsDir 'hood.bundle') 'imported map'
Register-DgmMod -GameDir $game -LoaderRoot $deploy -ModId 'coursestudio' -Name 'Course Studio' -Version '0.5.118' `
    -PluginPath $courseDll -Files @($courseDll) -Keep @($coursesDir, $mapsDir) -Installer 'Course Studio setup' | Out-Null
$status = Get-DgmLoaderStatus -GameDir $game -LoaderRoot $deploy
$ids = @($status.Mods | ForEach-Object { $_.Id })
Check 'and status shows both mods' (($ids -contains 'techdiscmod') -and ($ids -contains 'coursestudio'))
Check 'and both are enabled on disk' (@($status.Mods | Where-Object { $_.OnDisk -eq 'present' }).Count -eq 2)
Check 'and the ini still carries both keys' ((Read-Text $ini) -match '(?m)^enabled\s*=\s*true\s*$' -and (Read-Text $ini) -match 'ignore_disable_switch')
Check 'and adding the other mod left this mod''s dll alone' (Test-Path -LiteralPath $oursDll -PathType Leaf)

# ---------------------------------------------------------------- enable/disable alone
Say '- disabling either mod alone leaves the other fully playable, and re-enabling is one command'
$run = Run-Loader @('-Verb', 'disable', '-Mod', 'coursestudio', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and their dll was renamed aside' (Test-Path -LiteralPath ($courseDll + '.disabled') -PathType Leaf)
Check 'and our dll was not touched' (Test-Path -LiteralPath $oursDll -PathType Leaf)
$run = Run-Loader @('-Verb', 'disable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and ours can be renamed aside too' (Test-Path -LiteralPath ($oursDll + '.disabled') -PathType Leaf)
Check 'and their dll is still in place beside it' (Test-Path -LiteralPath ($courseDll + '.disabled') -PathType Leaf)
$null = Run-Loader @('-Verb', 'enable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
$null = Run-Loader @('-Verb', 'enable', '-Mod', 'coursestudio', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and both are back under their own names' ((Test-Path -LiteralPath $oursDll -PathType Leaf) -and (Test-Path -LiteralPath $courseDll -PathType Leaf))
Check 'and nothing is left renamed aside' (-not (Test-Path -LiteralPath ($oursDll + '.disabled')) -and -not (Test-Path -LiteralPath ($courseDll + '.disabled')))

# ---------------------------------------------------------------- an update over a switched-off mod
Say '- installing this mod again while it is switched off keeps it switched off, and leaves one dll'
$null = Run-Loader @('-Verb', 'disable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Write-File $oursDll 'a newer build'
$synced = @(Sync-DgmPluginSwitch -LoaderRoot $deploy -ModId 'techdiscmod' -PluginPath $oursDll)
Check 'and the dll this install brought took the name the switch says' `
    ((-not (Test-Path -LiteralPath $oursDll)) -and (Test-Path -LiteralPath ($oursDll + '.disabled')))
Check 'and one dll is left, not a dll beside its own renamed copy' `
    (@(Get-ChildItem -LiteralPath (Join-Path $deploy 'BepInEx\plugins') -Filter 'TechDiscInput*' -File).Count -eq 1)
Check 'and it is this install''s dll' ((Read-Text ($oursDll + '.disabled')).Trim() -eq 'a newer build')
$offState = @(Get-DgmLoaderStatus -GameDir $game -LoaderRoot $deploy).Mods | Where-Object { $_.Id -eq 'techdiscmod' }
Check 'and the record and the disk say the same thing' `
    ((@($offState).Count -eq 1) -and (@($offState)[0].OnDisk -eq 'disabled') -and (-not (@($offState)[0].Enabled)))
Check 'and a second run of the install changes nothing' (@(Sync-DgmPluginSwitch -LoaderRoot $deploy -ModId 'techdiscmod' -PluginPath $oursDll).Count -eq 0)
$null = Run-Loader @('-Verb', 'enable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and one command brings it back, still the newer dll' `
    ((Test-Path -LiteralPath $oursDll) -and ((Read-Text $oursDll).Trim() -eq 'a newer build') -and
     (-not (Test-Path -LiteralPath ($oursDll + '.disabled'))))
$null = Run-Loader @('-Verb', 'disable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
$null = Run-Loader @('-Verb', 'enable', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')

# ---------------------------------------------------------------- uninstall ours alone
Say '- uninstalling this mod leaves Course Studio installed and loading'
$run = Run-Loader @('-Verb', 'uninstall', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and it reported success' ($run.Code -eq 0)
Check 'and our plugin dll is gone' (-not (Test-Path -LiteralPath $oursDll -PathType Leaf))
Check 'and their plugin dll is still there' (Test-Path -LiteralPath $courseDll -PathType Leaf)
Check 'and their courses and maps are still there' ((Test-Path -LiteralPath (Join-Path $coursesDir 'HoodCornerDGC.json') -PathType Leaf) -and (Test-Path -LiteralPath (Join-Path $mapsDir 'hood.bundle') -PathType Leaf))
Check 'and the loader is still there for them' ((Test-Path -LiteralPath $ini -PathType Leaf) -and (Test-Path -LiteralPath (Join-Path $deploy 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') -PathType Leaf))
Check 'and the registry lists only Course Studio now' (@(Get-DgmRegistryMods (Get-DgmModRegistry $deploy) | ForEach-Object { $_['id'] }) -eq 'coursestudio')
Check 'and the manager stays for the mod that is left' ((Test-Path -LiteralPath (Get-DgmGuiExePath $deploy) -PathType Leaf) -and
    (Test-Path -LiteralPath $lnk -PathType Leaf))
Check 'and this mod''s copy in the loader survives its own uninstall, so the manager can put it back' `
    (Test-Path -LiteralPath (DgmPath $deploy 'mods\techdiscmod\TechDiscInput.Il2Cpp.dll') -PathType Leaf)
$offerAfter = Get-DgmModOffer (Get-DgmModRegistry $deploy) 'techdiscmod'
Check 'and the offer outlives the record, which is what makes it installable again' `
    ($offerAfter -and ($offerAfter['controlPanel'] -eq $panelExe))
$putBack = Run-Loader @('-Verb', 'install-offered', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and the manager can put this mod back with no setup program and no repo here' `
    (($putBack.Code -eq 0) -and (Test-Path -LiteralPath $oursDll -PathType Leaf))
Check 'and putting it back records the panel again' `
    ((Get-DgmRegistryMod (Get-DgmModRegistry $deploy) 'techdiscmod')['controlPanel'] -eq $panelExe)
$null = Run-Loader @('-Verb', 'uninstall', '-Mod', 'techdiscmod', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')

# ---------------------------------------------------------------- uninstall both
Say '- uninstalling the last mod removes the loader and leaves the game as Steam installed it'
$run = Run-Loader @('-Verb', 'uninstall', '-Mod', 'coursestudio', '-GameDir', $game, '-DeployDir', $deploy, '-SkipRecord')
Check 'and it reported success' ($run.Code -eq 0)
Check 'and their plugin dll is gone' (-not (Test-Path -LiteralPath $courseDll -PathType Leaf))
Check 'and the game folder keeps no ini' (-not (Test-Path -LiteralPath $ini -PathType Leaf))
Check 'and the game folder keeps no shim' (-not (Test-Path -LiteralPath (Join-Path $game 'winhttp.dll') -PathType Leaf))
Check 'and the game folder holds only the two files Steam put there' ((@(Get-ChildItem -LiteralPath $game -File | ForEach-Object { $_.Name }) | Sort-Object) -join ',' -eq 'Disc Golf Masters.exe,GameAssembly.dll')
Check 'and their courses survived all of it' (Test-Path -LiteralPath (Join-Path $coursesDir 'HoodCornerDGC.json') -PathType Leaf)
Check 'and the manager went with the loader' (-not (Test-Path -LiteralPath (Get-DgmGuiExePath $deploy) -PathType Leaf))
Check 'and its shortcut went with it' (-not (Test-Path -LiteralPath $lnk -PathType Leaf))

# ---------------------------------------------------------------- idempotent
Say '- installing twice changes nothing'
$gameB = New-GameFolder (Join-Path $scratch 'again\game')
$deployB = New-DeployFolder (Join-Path $scratch 'again\deploy')
$null = Run-Loader @('-Verb', 'install', '-GameDir', $gameB, '-DeployDir', $deployB, '-SkipRecord', '-ShortcutDir', $shellDir)
$before = @(Get-ChildItem -LiteralPath $gameB, $deployB -Recurse -File | ForEach-Object { $_.FullName }) | Sort-Object
$iniBefore = Read-Text (Join-Path $gameB 'doorstop_config.ini')
$run = Run-Loader @('-Verb', 'install', '-GameDir', $gameB, '-DeployDir', $deployB, '-SkipRecord', '-ShortcutDir', $shellDir)
$after = @(Get-ChildItem -LiteralPath $gameB, $deployB -Recurse -File | ForEach-Object { $_.FullName }) | Sort-Object
Check 'and the second install reported success' ($run.Code -eq 0)
Check 'and it changed no file list' (($before -join '|') -eq ($after -join '|'))
Check 'and it left the ini as it was' ((Read-Text (Join-Path $gameB 'doorstop_config.ini')) -eq $iniBefore)

Say '- a dry run says what it would do and does none of it'
$gameC = New-GameFolder (Join-Path $scratch 'dryrun\game')
$deployC = New-DeployFolder (Join-Path $scratch 'dryrun\deploy')
$run = Run-Loader @('-Verb', 'install', '-GameDir', $gameC, '-DeployDir', $deployC, '-SkipRecord', '-DryRun', '-ShortcutDir', $shellDryDir)
Check 'and nothing was written to the game folder' (@(Get-ChildItem -LiteralPath $gameC -File).Count -eq 2)
Check 'and no manager and no shortcut were written' `
    ((-not (Test-Path -LiteralPath (Get-DgmGuiExePath $deployC) -PathType Leaf)) -and
     (-not (Test-Path -LiteralPath $shellDryDir -PathType Container)))
Check 'and it still reported success' ($run.Code -eq 0)

Say '- a doorstop configuration from another framework is refused, not overwritten'
$gameD = New-GameFolder (Join-Path $scratch 'foreign\game')
$deployD = New-DeployFolder (Join-Path $scratch 'foreign\deploy')
$iniD = Join-Path $gameD 'doorstop_config.ini'
Write-File $iniD "[General]`r`nenabled = true`r`ntarget_assembly = D:\Other\BepInEx\core\BepInEx.Unity.IL2CPP.dll`r`n"
$iniBeforeD = Read-Text $iniD
$run = Run-Loader @('-Verb', 'install', '-GameDir', $gameD, '-DeployDir', $deployD, '-SkipRecord', '-ShortcutDir', $shellDir)
Check 'and the install refused with exit 4' ($run.Code -eq 4)
Check 'and the ini is exactly as it was' ((Read-Text $iniD) -eq $iniBeforeD)

Say '- an install made the old way, with this repo''s own marker, is adopted without breaking'
$gameE = New-GameFolder (Join-Path $scratch 'adopt\game')
$deployE = New-DeployFolder (Join-Path $scratch 'adopt\deploy')
Write-File (Join-Path $deployE 'BepInEx\plugins\CustomCourseLoader\CustomCourseLoader.dll') 'plugin'
Write-File (Join-Path $deployE 'BepInEx\plugins\CustomCourseLoader\Courses\HoodCornerDGC.json') 'course'
[System.IO.File]::WriteAllBytes((Join-Path $gameE 'winhttp.dll'),
    [System.Text.Encoding]::ASCII.GetBytes('PE stub Doorstop.Entrypoint:Start hands the process to doorstop.dll'))
Write-File (Join-Path $gameE 'doorstop_config.ini') ("[General]`r`n{0} (generated by tools\install-mod.ps1)`r`nenabled = true`r`ntarget_assembly={1}\BepInEx\core\BepInEx.Unity.IL2CPP.dll`r`n[Il2Cpp]`r`ncoreclr_path={1}\dotnet\coreclr.dll`r`n" -f '# TechDiscInput doorstop config', $deployE)
$iniE = Join-Path $gameE 'doorstop_config.ini'
$run = Run-Loader @('-Verb', 'adopt', '-GameDir', $gameE, '-DeployDir', $deployE, '-SkipRecord')
$iniTextE = Read-Text $iniE
Check 'and the adoption reported success' ($run.Code -eq 0)
Check 'and the old marker became the loader marker' ($iniTextE -match [regex]::Escape($LoaderMarker))
Check 'and the old marker is kept as a note of where it came from' ($iniTextE -match '# TechDiscInput doorstop config')
Check 'and ignore_disable_switch = true was added' ($iniTextE -match '(?m)^ignore_disable_switch\s*=\s*true\s*$')
$registryE = Get-DgmModRegistry $deployE
$idsE = @(Get-DgmRegistryMods $registryE | ForEach-Object { $_['id'] })
Check 'and both mods found in that folder are registered' (($idsE -contains 'techdiscmod') -and ($idsE -contains 'coursestudio'))
Check 'and the registry says this loader was adopted' ([bool]$registryE['adopted'])
Check 'and the other mod''s course file is where it was' (Test-Path -LiteralPath (Join-Path $deployE 'BepInEx\plugins\CustomCourseLoader\Courses\HoodCornerDGC.json') -PathType Leaf)

Say '- the verbs answer with codes a script can branch on'
Check 'and status on a folder that is not the game exits 3' ((Run-Loader @('-Verb', 'status', '-GameDir', (Join-Path $scratch 'notagame'), '-SkipRecord')).Code -eq 3)
Check 'and an unknown mod exits 6' ((Run-Loader @('-Verb', 'disable', '-Mod', 'nosuchmod', '-GameDir', $gameB, '-DeployDir', $deployB, '-SkipRecord')).Code -eq 6)
Check 'and an unknown verb exits 1' ((Run-Loader @('-Verb', 'wobble', '-GameDir', $gameB, '-SkipRecord')).Code -eq 1)

Say '- the interop audit fails a plugin that asks for a member this build does not answer'
$auditFixture = Join-Path $scratch 'audit'
foreach ($sub in @('v1', 'interop', 'bad', 'good')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $auditFixture $sub) | Out-Null
}
$pwsh = (Get-Command pwsh.exe -ErrorAction SilentlyContinue).Source
if ($pwsh) {
    $gen = Join-Path $scratch 'gen.ps1'
    Set-Content -LiteralPath $gen -Encoding ASCII -Value @'
param([string]$Dir)
$pack = Get-ChildItem 'C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\*\ref\*' -Directory |
    Sort-Object { try { [version]($_.Parent.Parent.Name) } catch { [version]'0.0' } } -Descending |
    Select-Object -First 1
$refs = @(Get-ChildItem $pack.FullName -Filter '*.dll' -File | ForEach-Object { $_.FullName })
$withVelocity = 'namespace UnityEngine { public class Rigidbody { public float velocity { get; set; } public float linearVelocity { get; set; } } }'
$without = 'namespace UnityEngine { public class Rigidbody { public float linearVelocity { get; set; } } }'
Add-Type -OutputAssembly (Join-Path $Dir 'v1\UnityEngine.PhysicsModule.dll') -OutputType Library -ReferencedAssemblies $refs -TypeDefinition $withVelocity
Add-Type -OutputAssembly (Join-Path $Dir 'interop\UnityEngine.PhysicsModule.dll') -OutputType Library -ReferencedAssemblies $refs -TypeDefinition $without
Add-Type -OutputAssembly (Join-Path $Dir 'bad\P.dll') -OutputType Library `
    -ReferencedAssemblies ($refs + (Join-Path $Dir 'v1\UnityEngine.PhysicsModule.dll')) `
    -TypeDefinition 'using UnityEngine; public class P { public static float V() { var r = new Rigidbody(); return r.velocity; } }'
Add-Type -OutputAssembly (Join-Path $Dir 'good\P.dll') -OutputType Library `
    -ReferencedAssemblies ($refs + (Join-Path $Dir 'interop\UnityEngine.PhysicsModule.dll')) `
    -TypeDefinition 'using UnityEngine; public class P { public static float V() { var r = new Rigidbody(); return r.linearVelocity; } }'
'@
    & $pwsh -NoProfile -ExecutionPolicy Bypass -File $gen -Dir $auditFixture 2>&1 | Out-Null
    $audit = Join-Path $repoRoot 'vendor\mod-loader\InteropAudit.ps1'
    $badOut = & $pwsh -NoProfile -ExecutionPolicy Bypass -File $audit -PluginDll (Join-Path $auditFixture 'bad\P.dll') `
        -InteropDir (Join-Path $auditFixture 'interop') -AllAssemblies 2>&1 | Out-String
    $badCode = $LASTEXITCODE
    Check 'and it fails a plugin that asks for the member this build renamed away' ($badCode -ne 0)
    Check 'and it names the member it cannot answer' ($badOut -match 'velocity')
    $goodOut = & $pwsh -NoProfile -ExecutionPolicy Bypass -File $audit -PluginDll (Join-Path $auditFixture 'good\P.dll') `
        -InteropDir (Join-Path $auditFixture 'interop') -AllAssemblies 2>&1 | Out-String
    Check 'and it passes the plugin this build answers' ($LASTEXITCODE -eq 0)
} else {
    Say '       (no pwsh on this machine: the interop audit needs PowerShell 7)'
    $script:fail += 3
}

# ---- where an install goes when nothing names a loader ------------------------------------------

# Both mods uninstalled leaves the game folder with no ini, and an install run from a checkout then
# answered the checkout's own staging folder - and brought a whole loader, core, coreclr and the game
# folder's shim, into a folder whose job is to hold what is staged for an install. The folder the last
# install used is recorded, and that record answers before the staging folder does.
. (Join-Path $repoRoot 'tools\dgm-paths.ps1')
$homeRepo = Join-Path $scratch 'home-repo'
$homeReal = Join-Path $scratch 'home-real'
Write-File (Join-Path $homeReal 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') 'plugin'
Write-File (Join-Path $homeRepo 'mod-home.txt') $homeReal
Check 'the folder the last install used answers when no ini does' `
    ((Resolve-DgmDeployDir -GameDir '' -RepoDir $homeRepo) -eq $homeReal)
Write-File (Join-Path $homeRepo 'mod-home.txt') (Join-Path $scratch 'home-deleted')
Check 'a record naming a folder that is gone answers nothing' `
    ((Resolve-DgmDeployDir -GameDir '' -RepoDir $homeRepo) -eq (Join-Path $homeRepo '_sandbox\deploy-il2cpp'))
$recorded = Set-DgmModHomeRecord -RepoDir $homeRepo -DeployDir $homeReal
Check 'and the install writes that record' ((Read-Text $recorded).Trim() -eq $homeReal)
$before = Read-Text $recorded
Set-DgmModHomeRecord -RepoDir $homeRepo -DeployDir $homeReal | Out-Null
Check 'and writing it again changes nothing' ((Read-Text $recorded) -eq $before)

# An install onto a loader that already carries this mod's plugin installs the build this checkout made,
# not the dll that is already in that folder. On this machine the deploy folder is the loader's home, so
# the file in it is the one already installed, and reading it first meant a fresh build never reached
# the plugin folder: the install reported success and the game kept loading the older dll.
$upGame = New-GameFolder (Join-Path $scratch 'up-game')
$upDeploy = New-DeployFolder (Join-Path $scratch 'up-deploy')
$upRepo = Join-Path $scratch 'up-repo'
$installedDll = Join-Path $upDeploy 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'
Write-File $installedDll 'the build already installed'
(Get-Item -LiteralPath $installedDll).LastWriteTimeUtc = (Get-Date).ToUniversalTime().AddDays(-7)
$builtDll = Join-Path $upRepo 'bin\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.dll'
Write-File $builtDll 'the build this checkout made'
$upArgs = @('-GameDir', $upGame, '-RepoDir', $upRepo, '-DeployDir', $upDeploy, '-LoaderRoot', $upDeploy,
            '-ShortcutDir', $shellDir)
$upOut = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
    @upArgs 2>&1 | ForEach-Object { "$_" }) -join "`n"
Check 'an install onto a loader that already holds this plugin takes the newer build' `
    (((Read-Text $installedDll) -replace "`r`n", "`n").Trim() -eq 'the build this checkout made')
Check 'and it names the folder that dll came from' ($upOut -like '*from *bin\TechDiscInput.Il2Cpp*')
$upRegistry = Join-Path $upDeploy 'loader-mods.json'
$upRecord = if (Test-Path -LiteralPath $upRegistry -PathType Leaf) {
    @( @(Get-Content -LiteralPath $upRegistry -Raw | ConvertFrom-Json).mods | Where-Object { $_.id -eq 'techdiscmod' } )
} else { @() }
Check 'and the record names this mod once, at the dll it loads' `
    (@($upRecord).Count -eq 1 -and ([IO.Path]::GetFullPath($upRecord[0].pluginPath) -ieq [IO.Path]::GetFullPath($installedDll)))
$upOut2 = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
    @upArgs 2>&1 | ForEach-Object { "$_" }) -join "`n"
Check 'and running that install again copies nothing' `
    (((Read-Text $installedDll) -replace "`r`n", "`n").Trim() -eq 'the build this checkout made' -and $upOut2 -notlike '*copy *TechDiscInput.Il2Cpp.dll*')
$upLoaderMod = Join-Path $upDeploy 'loader\ModLoader.ps1'
Check 'and the loader''s own copy of its tool is the pinned one here' `
    ((Read-Text $upLoaderMod) -eq (Read-Text $module))

# The manager this install brings, and where its shortcut went. An install that names no shortcut
# folder used to write one into the machine's real Start Menu, pointing at a scratch folder that the
# run then deleted - a window in a player's menu opening nothing, with nothing saying why. A loader
# home under the temp folder is now a fixture to the loader, so it takes only the folders named.
$upLnk = Join-Path $shellDir $guiShortcutName
Check 'and the manager this install brought has its shortcut in the scratch shell folder' `
    ((Test-Path -LiteralPath (Join-Path $upDeploy 'loader\DiscGolfMastersModManager.exe') -PathType Leaf) -and
     (Test-Path -LiteralPath $upLnk -PathType Leaf))
$noShellGame = New-GameFolder (Join-Path $scratch 'no-shell\game')
$noShellDeploy = New-DeployFolder (Join-Path $scratch 'no-shell\loader')
$noShellOut = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
    @('-GameDir', $noShellGame, '-RepoDir', (Join-Path $scratch 'no-shell\repo'),
      '-DeployDir', $noShellDeploy, '-LoaderRoot', $noShellDeploy) 2>&1 |
    ForEach-Object { "$_" }) -join "`n"
Check 'an install that names no shortcut folder still installs the manager' `
    (Test-Path -LiteralPath (Join-Path $noShellDeploy 'loader\DiscGolfMastersModManager.exe') -PathType Leaf)
Check 'and it says where the shortcut would have gone' ($noShellOut -match 'fixture')
Check 'and it wrote no shortcut into this machine''s Start Menu or Desktop' `
    (@(foreach ($lnk in @(Get-DgmStrayShortcutPaths (Get-DgmDefaultShortcutDirs -Desktop:$true))) {
         $target = Resolve-DgmFullPath (Get-DgmShortcutTarget $lnk)
         if ($target.ToLowerInvariant().StartsWith($scratch.ToLowerInvariant())) { $lnk }
     }).Count -eq 0)

# The deploy folder on this machine is the loader's own home, so what an install stages beside itself
# is already where the install writes it. PowerShell refuses to copy an item onto itself, which used
# to kill the install halfway - past the plugin, over its tuned-flight files.
$oneHome = New-DeployFolder (Join-Path $scratch 'one-home\loader')
Write-File (Join-Path $oneHome 'BepInEx\plugins\tuned-flight.cfg') 'the tuned flight already here'
$oneGame = New-GameFolder (Join-Path $scratch 'one-home\game')
$oneRepo = Join-Path $scratch 'one-home\repo'
New-Item -ItemType Directory -Force -Path $oneRepo | Out-Null
Write-File (Join-Path $oneRepo 'mod-version.txt') '0.1.0-fixture'
$oneText = (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'install-mod.ps1') `
    @('-GameDir', $oneGame, '-RepoDir', $oneRepo,
      '-DeployDir', $oneHome, '-LoaderRoot', $oneHome, '-ShortcutDir', $shellDir) 2>&1 |
    ForEach-Object { "$_" }) -join "`n"
$oneCode = $LASTEXITCODE
Check 'an install whose deploy folder is the loader itself completes' `
    (($oneCode -eq 0) -and ($oneText -notmatch 'Cannot overwrite'))
Check 'and it left the tuned-flight file that was already in place' `
    ((Read-Text (Join-Path $oneHome 'BepInEx\plugins\tuned-flight.cfg')).Trim() -eq 'the tuned flight already here')
Check 'and it registered this mod on that loader' `
    (@( @(Get-Content -LiteralPath (Join-Path $oneHome 'loader-mods.json') -Raw | ConvertFrom-Json).mods |
        Where-Object { $_.id -eq 'techdiscmod' } ).Count -eq 1)

# ---- the verbs a setup program runs when the other mod brought the loader ---------------------
#
# installer\techdisc-mod.iss asks the game folder's doorstop ini what starts a loader before it copies
# anything. When the game already answers with a loader Course Studio brought, this setup lays down no
# BepInEx and no coreclr of its own - a second loader beside the one the game starts is a loader nobody
# loads - and hands that loader this mod's plugin: the dll it carried in its own payload folder, which
# is not in that loader's plugin folder yet. -Dll names that dll, because nothing else on the command
# line says which dll this install is. These are the verbs that setup runs, so the promise it makes to
# a player is checked at the loader rather than only inside a compiled installer.
$ontoGame = New-GameFolder (Join-Path $scratch 'onto\game')
$ontoLoader = New-DeployFolder (Join-Path $scratch 'onto\loader')
$ontoHome = Join-Path $scratch 'onto\mod'
$stagedDll = Join-Path $ontoHome 'TechDiscMod\payload\TechDiscInput.Il2Cpp.dll'
Write-File $stagedDll 'the dll this setup carried'
$stagedCfg = Join-Path $ontoHome 'TechDiscMod\payload\com.techdisc.input.cfg'
Write-File $stagedCfg 'engine = SimulatedFlight'
$ontoCourseDll = Join-Path $ontoLoader 'BepInEx\plugins\CustomCourseLoader\CustomCourseLoader.dll'
$ontoCourses = Join-Path $ontoLoader 'BepInEx\plugins\CustomCourseLoader\Courses'
Write-File $ontoCourseDll 'their plugin'
Write-File (Join-Path $ontoCourses 'HoodCornerDGC.json') 'their course'
Write-File (Join-Path $ontoLoader 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') 'an older build is already on it'
# Course Studio brought that loader: the game's two files point at it, and its registry names them.
Write-DgmLoaderSwitch -GameDir $ontoGame -LoaderRoot $ontoLoader `
    -SourceShim (Join-Path $ontoLoader 'winhttp.dll') -BroughtInBy 'Course Studio' | Out-Null
Register-DgmMod -GameDir $ontoGame -LoaderRoot $ontoLoader -ModId 'coursestudio' -Name 'Course Studio' `
    -Version '0.5.118' -PluginPath $ontoCourseDll -Files @($ontoCourseDll) -Keep @($ontoCourses) | Out-Null
$ontoIni = Join-Path $ontoGame 'doorstop_config.ini'
$ontoIniBefore = Read-Text $ontoIni
$ontoOut = Run-Loader @('-Verb', 'install', '-GameDir', $ontoGame, '-DeployDir', $ontoLoader,
                        '-Dll', $stagedDll, '-Config', $stagedCfg, '-SkipRecord', '-ShortcutDir', $shellDir)
$ontoTarget = Join-Path $ontoLoader 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'
$ontoCfg = Join-Path $ontoLoader 'BepInEx\config\com.techdisc.input.cfg'
Check 'installing onto the other mod''s loader puts this mod''s dll on that loader' `
    (($ontoOut.Code -eq 0) -and (Test-Path -LiteralPath $ontoTarget -PathType Leaf))
Check 'and it is the dll -Dll named, not the one that was sitting in the plugin folder' `
    (((Read-Text $ontoTarget) -replace "`r`n", "`n").Trim() -eq 'the dll this setup carried')
Check 'and the game folder''s ini is left exactly as that loader wrote it' `
    ((Read-Text $ontoIni) -eq $ontoIniBefore)
Check 'and that ini still starts one loader, switched on and immune to DOORSTOP_DISABLE' `
    (($ontoIniBefore -match '(?m)^enabled\s*=\s*true\s*$') -and
     ($ontoIniBefore -match '(?m)^ignore_disable_switch\s*=\s*true\s*$') -and
     ($ontoIniBefore -match [regex]::Escape((Join-Path $ontoLoader 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))))
$ontoMods = @(Get-DgmRegistryMods (Get-DgmModRegistry $ontoLoader) | ForEach-Object { $_['id'] })
Check 'and the loader records both mods' (($ontoMods -contains 'coursestudio') -and ($ontoMods -contains 'techdiscmod'))
Check 'and status says which mod brought that loader in' `
    ((Run-Loader @('-Verb', 'status', '-GameDir', $ontoGame, '-DeployDir', $ontoLoader, '-SkipRecord')).Text -match 'brought in by  : Course Studio')
Check 'and the other mod''s plugin and its player content are untouched' `
    (((Read-Text $ontoCourseDll) -replace "`r`n", "`n").Trim() -eq 'their plugin' -and
     (Test-Path -LiteralPath (Join-Path $ontoCourses 'HoodCornerDGC.json') -PathType Leaf))
# The config goes beside the loader it is going onto, because that is where the plugin reads it. A
# setup program cannot copy it there with its own file list: what a setup copies is written into its
# uninstall log, and this mod's uninstall keeps its config - the play token in it is the player's, and
# a reinstall should come back to it. So the loader writes it, and only where none of ours is there.
Check 'and its config went beside that loader, where the plugin reads it' `
    ((Test-Path -LiteralPath $ontoCfg -PathType Leaf) -and
     ((Read-Text $ontoCfg) -replace "`r`n", "`n").Trim() -eq 'engine = SimulatedFlight')
Write-File $ontoCfg 'token = pasted-by-the-player'
$ontoAgain = Run-Loader @('-Verb', 'install', '-GameDir', $ontoGame, '-DeployDir', $ontoLoader,
                          '-Dll', $stagedDll, '-Config', $stagedCfg, '-SkipRecord', '-ShortcutDir', $shellDir)
Check 'and installing again left the config the player edited alone' `
    (($ontoAgain.Code -eq 0) -and
     ((Read-Text $ontoCfg) -replace "`r`n", "`n").Trim() -eq 'token = pasted-by-the-player')
Check 'and it said it kept that file' ($ontoAgain.Text -match 'kept .*com\.techdisc\.input\.cfg')

# Taking this mod off that loader is the loader's own verb - the setup's Uninstall asks for it, because
# the dll it put on somebody else's loader is not in its own install log. The other mod keeps its
# plugin, its courses and the loader, and the game folder keeps the two files that start it.
$ontoOff = Run-Loader @('-Verb', 'uninstall', '-Mod', 'techdiscmod', '-GameDir', $ontoGame,
                        '-DeployDir', $ontoLoader, '-SkipRecord')
$ontoModsAfter = @(Get-DgmRegistryMods (Get-DgmModRegistry $ontoLoader) | ForEach-Object { $_['id'] })
Check 'and uninstalling this mod takes its dll and its record off that loader' `
    (($ontoOff.Code -eq 0) -and (-not (Test-Path -LiteralPath $ontoTarget -PathType Leaf)) -and
     ($ontoModsAfter -contains 'coursestudio') -and (-not ($ontoModsAfter -contains 'techdiscmod')))
Check 'and the loader stays for the mod that brought it' `
    ((Test-Path -LiteralPath (Join-Path $ontoLoader 'BepInEx\core\BepInEx.Unity.IL2CPP.dll') -PathType Leaf) -and
     (Test-Path -LiteralPath $ontoCourseDll -PathType Leaf))
Check 'and the game still answers with that loader' `
    ((Test-Path -LiteralPath $ontoIni -PathType Leaf) -and (Test-Path -LiteralPath (Join-Path $ontoGame 'winhttp.dll') -PathType Leaf))
Check 'and the uninstall says the loader stays' ($ontoOff.Text -match 'loader after this: still there')
Check 'and this mod''s config is left beside that loader, as the play token in it is the player''s to keep' `
    ((Test-Path -LiteralPath $ontoCfg -PathType Leaf) -and
     ((Read-Text $ontoCfg) -replace "`r`n", "`n").Trim() -eq 'token = pasted-by-the-player')

if ($Keep) { Say "scratch kept at $scratch" }
else {
    try { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction Stop } catch { Say "scratch left behind: $scratch" }
}

Say "== $script:pass passed, $script:fail failed =="
if ($script:fail -gt 0) { exit 1 } else { exit 0 }
