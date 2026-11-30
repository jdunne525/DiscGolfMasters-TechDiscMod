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
    Written into the setup program and its file name. Left out, it is read from the plugin
    project's <Version> tag (src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj), which is
    the one place the mod's version is written.

.PARAMETER DeployDir
    Stage from a specific deploy folder instead of the one this machine's install points at.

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

# One place holds the mod's version: the plugin project. The setup program's name, its
# AppVersion and the marker line in the ini it writes all come from here, so they cannot drift
# from the plugin they carry.
if (-not $Version) {
    $PluginProj = DgmPath $RepoDir 'src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj'
    $Hit = Select-String -Path $PluginProj -Pattern '<Version>([^<]+)</Version>' | Select-Object -First 1
    if (-not $Hit) {
        throw "no <Version> in $PluginProj - the setup program's version is read from there, or pass -Version"
    }
    $Version = $Hit.Matches[0].Groups[1].Value.Trim()
    Write-Host "version: $Version (from $PluginProj)"
}

$GameDir = Find-DgmInstallDir -Chosen $GameDir
$DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir
$PayloadDir = DgmPath $RepoDir '_sandbox\installer-payload'
# The compiled setup program goes in the installer folder, next to the .iss. (The .iss names
# the same folder as its own OutputDir, so a plain ISCC run lands there too.)
$OutDir = DgmPath $RepoDir 'installer'

Write-Host "staging from: $DeployDir"

if (-not $NoBuild) {
    & (Join-Path $PSScriptRoot 'build-deploy-il2cpp.ps1') -DeployDir $DeployDir -GameDir $GameDir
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

# The plugin's config: what the mod does at the next launch. Shipped with the launch override
# off, so a swing throws with the game's own values until a Tech Disc throw arrives - the mod
# itself loads, because an installed mod loads.
$ModCfg = DgmPath $DeployDir 'BepInEx\config\com.techdisc.input.cfg'
if (-not (Test-Path $ModCfg)) { $ModCfg = DgmPath $RepoDir 'tools\normal-play.cfg' }
Copy-Item $ModCfg (DgmPath $PayloadDir 'mod\BepInEx\config\com.techdisc.input.cfg') -Force
$Shipped = Get-Content (DgmPath $PayloadDir 'mod\BepInEx\config\com.techdisc.input.cfg') -Raw
if ($Shipped -notmatch '(?m)^Enabled\s*=\s*false\s*$') {
    throw "the config the installer would ship does not have the launch override off: $ModCfg"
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

foreach ($f in @('mod.cmd', 'mod.ps1', 'dgm-paths.ps1', 'techdisc-token.cmd', 'techdisc-token.ps1',
                 'install-mod.ps1', 'uninstall-mod.ps1', 'normal-play.cfg')) {
    $src = DgmPath $RepoDir "tools\$f"
    if (Test-Path $src) { Copy-Item $src (DgmPath $PayloadDir "tools\$f") -Force }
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
Write-Host 'Hand that file to whoever plays: it finds the game through Steam, puts the mod in'
Write-Host 'C:\Games\DiscGolfMasters_TechDiscMod by default (or wherever is chosen), gives the'
Write-Host 'game folder the two files that load it - installed means it loads - leaves a'
Write-Host 'shortcut to the control panel, opens that panel when it finishes, and its'
Write-Host 'Uninstall removes exactly what it added.'
