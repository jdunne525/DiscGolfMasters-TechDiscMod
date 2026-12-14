<#
.SYNOPSIS
    Builds the installer you hand to somebody: TechDiscMod-Setup-<version>.exe.

.DESCRIPTION
    Stages the payload and runs Inno Setup's compiler (ISCC) on installer\techdisc-mod.iss.

    The payload is the shipped (IL2CPP) mod plus the tools around it:
      game\winhttp.dll          loader shim
      game\BepInEx\             loader, plugin, and the mod's config
      game\dotnet\              .NET 6 coreclr BepInEx 6 starts the game's domain with
      panel\                    the control panel
      tools\                    mod.cmd / techdisc-token.cmd and the scripts they run

    Nothing of the mod's own is written into the repo's tracked files; the payload goes to
    _sandbox and the compiled setup program is written into this repo's installer folder,
    next to the .iss it was compiled from. The installer itself finds the game folder at
    install time (see installer\techdisc-mod.iss) and installs the mod's files into
    C:\Games\DiscGolfMasters_TechDiscMod by default, two files in the game folder pointing at
    them - this script does not bake a path into either.

    Needs Inno Setup 6. It looks for ISCC next to this repo's own tools first, then the usual
    install locations. If none is found it prints how to get one and stops.

.PARAMETER Version
    Written into the setup program and its file name. Left out, it is worked out from git by
    tools\mod-version.psm1, which tools\mod-version.cmd runs: the newest release tag reachable from
    HEAD (v0.1.43 now; v0.1.0 was the first release), plus the commits since it on the last number,
    plus the first 8 characters of the newest commit - e.g. 0.1.16+ca6fca8a. The same string is
    passed to the plugin build, so the setup program and the plugin it carries are named for one
    version; the script checks the dll it staged before it compiles. Passing -Version overrides the
    automatic string in full, and is still handed to the plugin build, so an override still matches.

.PARAMETER DeployDir
    Stage from a specific deploy folder instead of the one this machine's install points at. The
    binaries are staged from it; the plugin's config is not - that comes from tools\normal-play.cfg
    whatever folder is staged, because a deploy folder's own config is what this machine's last run
    left behind.

.PARAMETER NoBuild
    Stage what is already deployed instead of building the plugin first.

.PARAMETER FrameworkDependentPanel
    Ship the panel as a framework-dependent build (a few MB) instead of self-contained
    (needs the .NET 8 desktop runtime on the machine, which the panel says so if missing).

.EXAMPLE
    tools\build-installer.cmd
#>
[CmdletBinding()]
param(
    [string]$Version = '',
    [string]$DeployDir,
    [string]$GameDir,
    [switch]$NoBuild,
    [switch]$FrameworkDependentPanel
)

$ErrorActionPreference = 'Stop'
$RepoDir = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# One place holds the mod's version: tools\mod-version.psm1, which reads the release tag and the
# commits since it from git. The setup program's name, its AppVersion, its file version info, the
# marker line in the ini it writes and the plugin dll it carries all come from the same string,
# so they cannot drift from each other. Imported as a module rather than dot-sourced: a dot-sourced
# script runs in this script's scope and would write its own parameter defaults over $RepoDir.
Import-Module (Join-Path $PSScriptRoot 'mod-version.psm1') -Force -Verbose:$false
$AskedVersion = $Version
if ($Version) {
    $Version = $Version.Trim()
    Write-Host "version: $Version (as asked for, with -Version)"
} else {
    $V = Get-ModVersion -RepoDir $RepoDir
    $Version = $V.Full
    Write-Host "version: $Version  ($($V.Source), $($V.CommitsSinceBase) commit(s) since, build $($V.Build))"
    if ($V.Dirty) { Write-Host '  note: tracked files are edited and not committed, so this build is not the commit the version names' }
}
# The setup program's own file version info holds a plain number - 0.1.16 out of 0.1.16+ca6fca8a -
# and the .iss takes that part off the version itself. A version with no numeric part to take would
# fail in Inno Setup with a message about a directive, so it is refused here instead.
if ($Version -notmatch '^\d+\.\d+\.\d+') {
    throw "the version '$Version' has no numeric part like 0.1.16 for the setup program's file version info"
}

$GameDir = Find-DgmInstallDir -Chosen $GameDir
# A deploy folder named on the command line is what gets staged; otherwise the game's own ini
# answers, which is what makes this stage what this machine's install actually points at rather
# than a folder of the same name nearby.
if (-not $DeployDir) { $DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir }
$PayloadDir = DgmPath $RepoDir '_sandbox\installer-payload'
# The compiled setup program goes in the installer folder, next to the .iss. (The .iss names
# the same folder as its own OutputDir, so a plain ISCC run lands there too.)
$OutDir = DgmPath $RepoDir 'installer'

Write-Host "staging from: $DeployDir"

if (-not $NoBuild) {
    # The build writes its stamped dll into the staging folder, and on a machine where the mod is
    # installed that folder is the loader's home - the folder the game loads from. A setup program
    # compiled under a version someone named (-Version, e.g. a 0.0.0+check build made to prove the
    # .iss compiles) would then leave the player holding a check build. Say so rather than doing it.
    $liveDll = DgmPath $DeployDir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll'
    if ($AskedVersion -and (Test-Path -LiteralPath (DgmPath $DeployDir 'loader-mods.json') -PathType Leaf) -and
        (Test-Path -LiteralPath $liveDll -PathType Leaf)) {
        $liveStamp = [string]([System.Diagnostics.FileVersionInfo]::GetVersionInfo($liveDll).ProductVersion)
        if ($liveStamp -and $liveStamp -ne $Version) {
            throw "$DeployDir is a loader with mods installed on it, and its plugin says '$liveStamp'; building this setup under '$Version' would replace the plugin that game loads. Compile the setup from what is deployed with -NoBuild, or build into a staging folder of your own with -DeployDir <folder>."
        }
    }
    & (Join-Path $PSScriptRoot 'build-deploy-il2cpp.ps1') -DeployDir $DeployDir -GameDir $GameDir -ModVersion $Version
}

# ---- what has to be in place before anything is copied ------------------------------------
$Required = @(
    (DgmPath $DeployDir 'winhttp.dll'),
    (DgmPath $DeployDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'),
    (DgmPath $DeployDir 'dotnet\coreclr.dll'),
    (DgmPath $DeployDir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll')
)
$Missing = $Required | Where-Object { -not (Test-Path $_) }
if ($Missing) {
    throw "not deployed yet: $($Missing -join ', ')  - run tools\build-deploy-il2cpp.ps1 first (this script does that unless -NoBuild)"
}

Write-Host 'staging payload...'
if (Test-Path $PayloadDir) { Remove-Item $PayloadDir -Recurse -Force }
# 'mod' because these files go into the mod's own folder, not into the game: the game is given
# winhttp.dll and a doorstop_config.ini that points here.
New-Item -ItemType Directory -Force -Path (DgmPath $PayloadDir 'mod\BepInEx'),
    (DgmPath $PayloadDir 'mod\BepInEx\core'),
    (DgmPath $PayloadDir 'mod\dotnet'), (DgmPath $PayloadDir 'tools'), (DgmPath $PayloadDir 'panel') | Out-Null

Copy-Item (DgmPath $DeployDir 'winhttp.dll') (DgmPath $PayloadDir 'mod\winhttp.dll') -Force
# The contents into the folders staged above, not the folders themselves: Copy-Item drops a
# source folder *inside* an existing destination, which would put coreclr.dll at
# dotnet\dotnet\coreclr.dll and leave the loader looking for a file that is not there - the
# game then starts with no mod at all and no message saying so.
Copy-Item (DgmPath $DeployDir 'BepInEx\core\*') (DgmPath $PayloadDir 'mod\BepInEx\core') -Recurse -Force
Copy-Item (DgmPath $DeployDir 'dotnet\*') (DgmPath $PayloadDir 'mod\dotnet') -Recurse -Force
New-Item -ItemType Directory -Force -Path (DgmPath $PayloadDir 'mod\BepInEx\plugins'),
    (DgmPath $PayloadDir 'mod\BepInEx\config') | Out-Null
Copy-Item (DgmPath $DeployDir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') `
    (DgmPath $PayloadDir 'mod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll') -Force

# The loader's own config must not reach out to the internet for its unity libs: the payload
# carries no interop assemblies, so BepInEx generates its proxies in the game process, which
# is what the deploy folder's build marker says it did.
$BepInExCfg = DgmPath $DeployDir 'BepInEx\config\BepInEx.cfg'
if (Test-Path $BepInExCfg) { Copy-Item $BepInExCfg (DgmPath $PayloadDir 'mod\BepInEx\config\BepInEx.cfg') -Force }

# The plugin's config: what the mod does at the next launch. It comes from the repo's own
# tools\normal-play.cfg, not from the deploy folder, because the deploy folder's file is what this
# machine's last run left behind - BepInEx rewrites it on every change in game, and a session that
# was measuring an engine leaves TechDisc.AlwaysUseSelectedEngine and TechDisc.PuttingUsesSelectedEngine
# on and TechDisc.FlightEngine on the engine it was testing. A setup program handed out with those on
# would fly a person's own swings and their putts on that engine, and that is not what the setup
# program promises. tools\normal-play.cfg is the file tools\mod.cmd play-normal writes back for play,
# so shipping it is installing the game as shipped, with the mod loaded.
$ModCfg = DgmPath $RepoDir 'tools\normal-play.cfg'
if (-not (Test-Path $ModCfg)) { throw "no tools\normal-play.cfg to ship as the plugin's config: $ModCfg" }
Copy-Item $ModCfg (DgmPath $PayloadDir 'mod\BepInEx\config\com.techdisc.input.cfg') -Force
$Shipped = Get-Content (DgmPath $PayloadDir 'mod\BepInEx\config\com.techdisc.input.cfg') -Raw

# The shipped config read as keys rather than as text. A BepInEx config's comment lines are the
# plugin's own descriptions and name other keys in their prose, so a pattern over the file answers
# about a paragraph; this reads the line that sets a key. The variables are named in full: PowerShell
# names are case-insensitive, and `$v` here would have written over `$V`, the version object this
# script prints at the end - which is how a build named for git once reported itself as hand-typed.
function ShippedCfgValue([string]$Text, [string]$CfgKey) {
    foreach ($line in $Text -split "`r?`n") {
        if ($line.StartsWith('#') -or -not $line.Contains('=')) { continue }
        $partKey, $partVal = $line.Split('=', 2)
        if ($partKey.Trim() -eq $CfgKey) { return $partVal.Trim() }
    }
    return $null
}
if ((ShippedCfgValue $Shipped 'Enabled') -ne 'false') {
    throw "the config the installer would ship does not have the launch override off: $ModCfg"
}

# The switches that change how a disc flies, what the wind on a disc is, or what the plugin does to
# the game's own screens, each refused in the shipped config. Every one of them is a measurement
# run's setup or a box a person ticks in the panel; none of them is a release's default, and this is
# the one place a run's config could reach somebody else's game. The three switches the flight
# selection replaced are not on this list: they are the selected engine said another way, and the
# check below makes them agree with it instead of refusing them.
foreach ($CfgKey in @('AlwaysUseSelectedEngine', 'PuttingUsesSelectedEngine', 'ForceDisableWind',
                 'TestFlightEngine',
                 'DrivingRangeOnHole', 'NoWind', 'RecordFlight', 'FixDisc', 'EnableUIDriver',
                 'LogPowerSamples')) {
    if ((ShippedCfgValue $Shipped $CfgKey) -eq 'true') {
        throw "the config the installer would ship turns $CfgKey on ($CfgKey = true in $ModCfg)"
    }
}
# Keys that name something a run asks for - a wind that is not the hole's, a file of throws to read,
# a CSV to write, a disc to force, a tuning file, a layout to press, a token file. Normal play names
# none of them, and a path out of this machine would name a file nobody else has.
foreach ($CfgKey in @('WindOverride', 'FlightLogFile', 'ThrowScriptFile', 'TunedFlightFile',
                 'DrivingRangeLayout', 'DrivingRangeBaseLayout', 'TokenFile',
                 'FixDiscMold', 'SessionTag', 'ThrowLogFile')) {
    $CfgVal = ShippedCfgValue $Shipped $CfgKey
    if ($CfgVal) { throw "the config the installer would ship names $CfgKey ($CfgKey = $CfgVal in $ModCfg)" }
}
# The flight selection a person meets on first launch. TechDiscWithWind is the app's default engine -
# the path the TechDisc servers computed for a Tech Disc throw, with the game's own wind terms on it -
# and tools\normal-play.cfg names it, so a setup program ships the same play `tools\mod.cmd
# play-normal` writes back. A value that names no engine is refused rather than shipped: the plugin
# rewrites it at the first launch, which is a config arriving one way and playing another.
$Selected = ShippedCfgValue $Shipped 'FlightEngine'
if ($Selected -ne 'TechDiscWithWind') {
    throw "the config the installer would ship does not select the app's default engine TechDiscWithWind ($Selected in $ModCfg)"
}
# The three switches that selection replaced are the same engine said another way, so a payload says
# it once: each is expected to hold what $Selected needs rather than to be off, because the default
# engine is a path flown with the game's wind. A file that names the engine one way and a switch the
# other is what a measurement run leaves behind, and is the thing this refuses.
$Wanted = @{ 'SimulatedFlight' = ($Selected -eq 'TechDiscNoWind' -or $Selected -eq 'TechDiscWithWind');
             'SimulatedFlightWind' = ($Selected -eq 'TechDiscWithWind');
             'TunedFlight' = ($Selected -eq 'TunedBaseGameEngine') }
foreach ($CfgKey in @('SimulatedFlight', 'SimulatedFlightWind', 'TunedFlight')) {
    $Want = 'false'
    if ($Wanted[$CfgKey]) { $Want = 'true' }
    $Have = ShippedCfgValue $Shipped $CfgKey
    if ($Have -ne $Want) {
        throw "the config the installer would ship says $CfgKey = $Have while $Selected is the selected engine, which needs $Want ($ModCfg)"
    }
}
# And no credential: the plugin reads the Play token from a file next to the game's own data and the
# config only names such a file, which normal play leaves unnamed. The panel is the only thing that
# writes a token, and it writes it outside the mod's folder.
if ($Shipped -match '(?im)bearer\s+[A-Za-z0-9._-]') {
    throw "the config the installer would ship carries a bearer token: $ModCfg"
}

# What the setup program hands the loader, checked in the payload rather than in the deploy
# folder: the ini written at install time points at these exact paths inside the mod's folder,
# so a file that landed somewhere else here is a game that starts with no mod and no word
# about it.
$InPayload = @(
    (DgmPath $PayloadDir 'mod\winhttp.dll'),
    (DgmPath $PayloadDir 'mod\BepInEx\core\BepInEx.Unity.IL2CPP.dll'),
    (DgmPath $PayloadDir 'mod\dotnet\coreclr.dll'),
    (DgmPath $PayloadDir 'mod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll'),
    (DgmPath $PayloadDir 'mod\BepInEx\config\com.techdisc.input.cfg')
)
$Absent = $InPayload | Where-Object { -not (Test-Path $_) }
if ($Absent) { throw "the staged payload is missing $($Absent -join ', ') - the loader would look at those paths and find nothing" }

# The version the payload carries, read out of the plugin dll rather than assumed: the game logs
# this string at Awake, so a setup program named for a different one would promise a build the
# game then contradicts. -NoBuild stages what is already deployed, which is exactly when this
# catches an older dll.
$Stamped = [System.Diagnostics.FileVersionInfo]::GetVersionInfo((DgmPath $PayloadDir 'mod\BepInEx\plugins\TechDiscInput.Il2Cpp.dll')).ProductVersion
if ($Stamped -ne $Version) {
    throw "the plugin in the payload says '$Stamped' and this setup program would be named '$Version' - they must match. Run tools\build-deploy-il2cpp.ps1 -ModVersion `"$Version`" (which build-installer.ps1 does itself unless -NoBuild was passed)."
}
Write-Host "the plugin the payload carries: v$Stamped"

foreach ($f in @('mod.cmd', 'mod.ps1', 'dgm-paths.ps1', 'techdisc-token.cmd', 'techdisc-token.ps1',
                 'install-mod.ps1', 'uninstall-mod.ps1', 'normal-play.cfg',
                 'loader.cmd', 'loader.ps1', 'interop-audit.ps1', 'pin-loader.ps1')) {
    $src = DgmPath $RepoDir "tools\$f"
    if (Test-Path $src) { Copy-Item $src (DgmPath $PayloadDir "tools\$f") -Force }
}

# The loader library travels with the installed tools, where the installed tools look for it: a
# payload mirrors the repo, so vendor\mod-loader sits beside tools\ rather than inside it, and the
# installed loader.ps1, install-mod.ps1 and mod.ps1 find it at the parent of their own tools folder
# exactly as the repo's do. A person who installed with the setup program can still switch either
# mod off, read the loader's status and adopt an old install - the same verbs the repo's tools answer
# with, and the same pinned file the repo's sync check guards.
$VendorSrc = DgmPath $RepoDir 'vendor\mod-loader'
if (Test-Path -LiteralPath $VendorSrc -PathType Container) {
    $VendorOut = DgmPath $PayloadDir 'vendor\mod-loader'
    New-Item -ItemType Directory -Force -Path $VendorOut | Out-Null
    foreach ($f in @(Get-ChildItem -LiteralPath $VendorSrc -File -Force)) {
        Copy-Item -LiteralPath $f.FullName -Destination (DgmPath $VendorOut $f.Name) -Force
    }
    # The loader's manager and its command line ship with this mod: the setup installs them onto the
    # loader, so the player who installed the mod gets the window that lists both mods without ever
    # seeing the loader repo. A payload without them cannot be built into a setup. The manager's own dll
    # is named beside its launcher because the launcher is only a launcher: it runs that dll, and a
    # payload carrying the launcher alone would give a player a shortcut that opens an error.
    foreach ($need in @('ModLoader.ps1', 'loader-cli.ps1', 'DiscGolfMastersModManager.exe', 'DiscGolfMastersModManager.dll')) {
        if (-not (Test-Path -LiteralPath (DgmPath $VendorSrc $need) -PathType Leaf)) {
            throw "the pinned loader under vendor\mod-loader is missing $need. Pin it with tools\pin-loader.ps1 (the manager is built in the loader repo by tools\build-gui.ps1): this setup installs the mod loader's manager with the mod, so it cannot ship without it."
        }
    }
    Write-Host "the pinned loader the installed tools carry: $(Split-Path -Parent $VendorOut) - library, command line, manager"
}

Copy-Item (DgmPath $RepoDir 'installer\README-installed.txt') (DgmPath $PayloadDir 'README-installed.txt') -Force

Write-Host "publishing the control panel ($(if ($FrameworkDependentPanel) { 'framework-dependent' } else { 'self-contained' }))..."
$PanelProj = DgmPath $RepoDir 'src\TechDiscModGui\TechDiscModGui.csproj'
$PanelOut = DgmPath $PayloadDir 'panel'
$SelfContained = -not $FrameworkDependentPanel
& dotnet publish $PanelProj -c Release -r win-x64 --self-contained $SelfContained `
    -p:PublishSingleFile=false -p:DebugType=none -p:SatelliteResourceLanguages=en -o $PanelOut
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
Get-ChildItem $PanelOut -Filter '*.pdb' -Recurse | Remove-Item -Force
if (-not (Test-Path (DgmPath $PanelOut 'TechDiscModGui.exe'))) { throw 'the panel publish produced no TechDiscModGui.exe' }

# ---- compile ------------------------------------------------------------------------------
$Iscc = $null
foreach ($c in @(
    (DgmPath $RepoDir '_sandbox\innosetup\ISCC.exe'),
    (DgmPath $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
    'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
    'C:\Program Files\Inno Setup 6\ISCC.exe'
)) {
    if (Test-Path $c) { $Iscc = $c; break }
}
if (-not $Iscc) {
    $found = Get-Command iscc -ErrorAction SilentlyContinue
    if ($found) { $Iscc = $found.Source }
}
if (-not $Iscc) {
    throw @'
Inno Setup 6 is not installed, so there is no ISCC to compile installer\techdisc-mod.iss with.
Get it from the releases at https://github.com/jrsoftware/issrc/releases (innosetup-6.*.exe),
and install it where this repo's tools can find it, e.g.:

  innosetup-6.7.4.exe /CURRENTUSER /VERYSILENT /NORESTART /DIR="<repo>\_sandbox\innosetup"

Then run tools\build-installer.cmd again.
'@
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
Write-Host "compiling with $Iscc ..."
& $Iscc "/DAppVersion=$Version" "/O$OutDir" (DgmPath $RepoDir 'installer\techdisc-mod.iss')
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }

$Setup = DgmPath $OutDir "TechDiscMod-Setup-$Version.exe"
if (-not (Test-Path $Setup)) { throw "ISCC reported success but no $Setup" }
$Mb = [math]::Round((Get-Item $Setup).Length / 1MB, 1)
Write-Host ''
Write-Host "installer: $Setup  ($Mb MB)"
$From = if ($V) { "$($V.Tag), $($V.CommitsSinceBase) commit(s) since it, built at commit $($V.Hash)" } else { 'the -Version argument' }
Write-Host "  version v$Version, from $From"
Write-Host 'Hand that file to whoever plays: it finds the game through Steam, puts the mod in'
Write-Host 'C:\Games\DiscGolfMasters_TechDiscMod by default (or wherever is chosen), brings the'
Write-Host 'shared mod loader onto a game that has none - or installs onto the loader the other'
Write-Host 'mod brought, adding only this mod''s plugin - and gives that loader its window, the'
Write-Host 'Disc Golf Masters Mod Manager, with a shortcut of its own. It leaves a shortcut to'
Write-Host 'this mod''s control panel, opens that panel when it finishes, and its Uninstall'
Write-Host 'removes exactly what it added - the loader last, when no other mod loads through it.'
