# Builds src\TechDiscInput.Il2Cpp (the IL2CPP build of the mod) and stages it into
# the BepInEx 6 deploy folder that install-mod.ps1 points the game at.
#
#   powershell -File tools\build-deploy-il2cpp.ps1
#
# Needs: .NET SDK (dotnet), the proxy assemblies for the install you are targeting
# (tools\gen-proxies.ps1 produces them), and Windows' bsdtar (System32\tar.exe),
# which handles zips on this machine where Expand-Archive's module does not load.
#
# The deploy folder holds BepInEx 6 Unity.IL2CPP plus the .NET 6 coreclr it loads the
# game's IL2CPP domain with. BepInEx 6 has no stable release, so this fetches the
# CI bleeding-edge build from the BepInEx master workflow through nightly.link (no
# GitHub login needed) and pins the run it came from in BepInEx\.bepinex_build.

param(
    [string]$RepoDir = (Split-Path -Parent $PSScriptRoot),
    [string]$DeployDir = "$RepoDir\_sandbox\deploy-il2cpp",
    # The compile-time reference set for the game's own types. Left empty - the usual case - the
    # installed loader's BepInEx\interop is used when there is one, and the scratch proxies this
    # script's default names otherwise (see step 1). Naming a folder here overrides that.
    [string]$ProxyDir = '',
    # only used to report where the proxies came from; the compile reads ProxyDir
    [string]$GameDir = 'G:\Games\steam_joe\steamapps\common\Disc Golf Masters',
    # a BepInEx-Unity.IL2CPP-win-x64 zip (or the CI bundle of them) to use instead of downloading
    [string]$BepInExZip = '',
    # The version to stamp into the plugin. Left out, the plugin's own StampModVersion target
    # works it out from git with tools\mod-version.ps1. tools\build-installer.ps1 passes the
    # string it names its setup program for, so the dll and the setup program are one version.
    [string]$ModVersion = ''
)

$ErrorActionPreference = 'Stop'

# Every folder below is handed to MSBuild as a property, and MSBuild resolves a relative path against
# the project folder rather than the folder the script was run from: a caller who named a staging
# folder with `-DeployDir _sandbox\scratch` got references that point at nothing and a build of 393
# "type or namespace not found" errors. Each folder is made absolute once, here.
function FullPath([string]$Path) {
    if (-not $Path) { return '' }
    [System.IO.Path]::GetFullPath($Path.TrimEnd('\', '/'))
}
$RepoDir = FullPath $RepoDir
$DeployDir = FullPath $DeployDir
$GameDir = FullPath $GameDir
$BepInExZip = FullPath $BepInExZip

$tar = "${env:SystemRoot}\System32\tar.exe"

# ---- 1. the reference set -------------------------------------------------------------
# The set that means anything is the one the installed game's own build produced. The 2026-12-16
# game update moved it to IL2CPP metadata 108: tools\gen-proxies.ps1 cannot regenerate the
# scratch proxies (its pinned Cpp2IL stops at 106), and the loader's BepInEx\interop - regenerated
# for the new build on its first run under it - is the shape the game now has. A plugin compiled
# against anything else binds to a shape the game no longer carries: a type the update renamed
# (Dgm.ActionWheelUI) fails the build, and a stub whose accessor the regeneration changed fails
# it too. So the installed loader's folders are the reference set whenever it answers, and the
# scratch proxies are the fallback for a machine with no install yet.
$loaderRoot = ''
try {
    $loaderScript = Join-Path $PSScriptRoot 'loader.ps1'
    if (Test-Path -LiteralPath $loaderScript -PathType Leaf) {
        $found = (& powershell -NoProfile -ExecutionPolicy Bypass -File $loaderScript -Verb path 2>&1 | ForEach-Object { "$_" })
        if ($LASTEXITCODE -eq 0) {
            $loaderRoot = ($found | Where-Object { "$$_".Trim() } | Select-Object -Last 1).Trim()
        }
    }
} catch { $loaderRoot = '' }
$loaderInterop = if ($loaderRoot) { Join-Path $loaderRoot 'BepInEx\interop' } else { '' }
$loaderCore = if ($loaderRoot) { Join-Path $loaderRoot 'BepInEx\core' } else { '' }

if (-not $ProxyDir) {
    if ($loaderInterop -and (Test-Path -LiteralPath (Join-Path $loaderInterop 'Assembly-CSharp.dll'))) {
        $ProxyDir = $loaderInterop
        Write-Host "compiling against the installed loader's interop: $ProxyDir"
    } else {
        $ProxyDir = "$RepoDir\_sandbox\dump\proxies"
        Write-Host "no installed loader to read interop from - compiling against the scratch proxies in $ProxyDir"
    }
}
$ProxyDir = FullPath $ProxyDir
$proxy = Join-Path $ProxyDir 'Assembly-CSharp.dll'
if (-not (Test-Path -LiteralPath $proxy -PathType Leaf)) {
    throw "No proxies in $ProxyDir - the installed loader's interop answered nothing and the scratch proxies are not generated: run the game once under the loader, or tools\gen-proxies.ps1 -GameDir `"$GameDir`" on a build whose metadata it reads."
}

# ---- 2. BepInEx 6 Unity.IL2CPP ---------------------------------------------------
$core = Join-Path $DeployDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'
if (-not (Test-Path $core)) {
    New-Item -ItemType Directory -Force -Path $DeployDir | Out-Null

    if (-not $BepInExZip) {
        $BepInExZip = "$RepoDir\_sandbox\bepinex_il2cpp_ci.zip"
        Write-Host 'Fetching the BepInEx 6 bleeding-edge CI build (BepInEx master, Build workflow)...'
        $runs = (Invoke-RestMethod 'https://api.github.com/repos/BepInEx/BepInEx/actions/workflows/build.yml/runs?status=success&branch=master&per_page=5').workflow_runs
        $picked = $null
        foreach ($run in $runs) {
            $arts = (Invoke-RestMethod $run.artifacts_url).artifacts |
                Where-Object { $_.name -like 'BepInEx_CI_BleedingEdge_*' }
            if ($arts) { $picked = [pscustomobject]@{ run = $run; art = $arts[0] }; break }
        }
        if (-not $picked) { throw 'No BepInEx_CI_BleedingEdge artifact on the master Build workflow.' }
        $url = "https://nightly.link/BepInEx/BepInEx/actions/runs/$($picked.run.id)/$($picked.art.name).zip"
        Write-Host "  $url"
        Invoke-WebRequest $url -OutFile $BepInExZip
        # Which run this runtime came from is recorded after it is unpacked, below. Written here it
        # needed a BepInEx folder that a new deploy folder does not have yet - a fresh checkout, or
        # the scratch folder tools\build-installer.ps1 names - and the build failed on the marker
        # before the runtime was laid down.
        $pinnedRun = "$($picked.art.name)`n$url"
    }

    # the CI bundle carries one zip per runtime/platform; take the win-x64 IL2CPP one
    $tmp = Join-Path $env:TEMP ("bepinex-il2cpp-" + [guid]::NewGuid().ToString('n'))
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    & $tar -xf $BepInExZip -C $tmp '*Unity.IL2CPP-win-x64*'
    if ($LASTEXITCODE -ne 0) { throw "tar failed ($LASTEXITCODE) extracting $BepInExZip" }
    $inner = Get-ChildItem $tmp -Filter '*Unity.IL2CPP-win-x64*.zip' | Select-Object -First 1
    if (-not $inner) { throw "no Unity.IL2CPP win-x64 zip inside $BepInExZip" }
    & $tar -xf $inner.FullName -C $DeployDir
    if ($LASTEXITCODE -ne 0) { throw "tar failed ($LASTEXITCODE) extracting $($inner.FullName)" }
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue

    # The run the runtime came from, recorded now that BepInEx exists beside it.
    if ($pinnedRun) {
        Set-Content -Path (Join-Path $DeployDir 'BepInEx\.bepinex_build') -Value $pinnedRun -Encoding ASCII
    }

    # doorstop's own config belongs in the game folder, not in the deploy folder
    Remove-Item (Join-Path $DeployDir 'doorstop_config.ini') -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $DeployDir 'changelog.txt') -Force -ErrorAction SilentlyContinue
}

if (-not (Test-Path $core)) { throw "BepInEx 6 Unity.IL2CPP not in $DeployDir\BepInEx\core" }
# The compile reads the loader the game actually runs when there is one: the staged deploy
# folder's core is what an install without the loader brings, but this machine's install is the
# loader's own root, and a plugin compiled against a different Il2CppInterop.Runtime binds to an
# API the loader does not carry.
$bepInExDir = Join-Path $DeployDir 'BepInEx\core'
if ($loaderCore -and (Test-Path -LiteralPath (Join-Path $loaderCore 'BepInEx.Unity.IL2CPP.dll'))) {
    $bepInExDir = $loaderCore
    Write-Host "compiling against the installed loader's core: $bepInExDir"
}

# ---- 2b. let BepInEx build proxies without Unity's base libraries ----------------
# Inside the game, BepInEx rebuilds the same proxy assemblies the plugin was compiled
# against. To do that it wants Unity's managed base libraries, downloaded from
# unity.bepinex.dev/libraries/<version>.zip - and that URL is a 404 for Unity
# 6000.3.27, which this build ships, so generation fails and no plugin loads.
# An empty UnityBaseLibrariesSource means "don't fetch, don't unstrip": the proxies
# come from the game's own metadata alone, exactly like tools\gen-proxies.ps1 output,
# so compile-time and runtime proxies agree.
$cfg = Join-Path $DeployDir 'BepInEx\config\BepInEx.cfg'
New-Item -ItemType Directory -Force -Path (Split-Path $cfg) | Out-Null
$text = if (Test-Path $cfg) { Get-Content $cfg -Raw } else { '' }
if ($text -match '(?m)^\s*UnityBaseLibrariesSource\s*=') {
    $text = [regex]::Replace($text, '(?m)^\s*UnityBaseLibrariesSource\s*=.*$', 'UnityBaseLibrariesSource =')
}
elseif ($text -match '(?m)^\s*\[IL2CPP\]\s*$') {
    $text = [regex]::Replace($text, '(?m)^(\s*\[IL2CPP\]\s*)$', "`$1`r`nUnityBaseLibrariesSource =")
}
else {
    $text = $text.TrimEnd() + "`r`n[IL2CPP]`r`nUnityBaseLibrariesSource =`r`n"
}
Set-Content -Path $cfg -Value $text -Encoding ASCII
# a half-finished download leaves an empty unity-libs folder, and the generator then
# looks for Unity assemblies in it and finds none
$unityLibs = Join-Path $DeployDir 'BepInEx\unity-libs'
if (Test-Path $unityLibs) { Remove-Item $unityLibs -Recurse -Force }

# ---- 3. build --------------------------------------------------------------------
# The version is passed only when it was asked for: with nothing passed, the plugin's own
# StampModVersion target runs tools\mod-version.ps1 and stamps what git answers.
if ($ModVersion) {
    dotnet build "$RepoDir\src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj" -c Release `
        -p:ProxyDir="$ProxyDir" -p:BepInExDir="$bepInExDir" -p:ModVersion="$ModVersion" | Out-Host
} else {
    dotnet build "$RepoDir\src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj" -c Release `
        -p:ProxyDir="$ProxyDir" -p:BepInExDir="$bepInExDir" | Out-Host
}
# bin/ keeps the previous build's dll, so staging only what the build just produced is
# what stops a failed compile from being run as if it had succeeded
if ($LASTEXITCODE -ne 0) { throw "plugin build failed ($LASTEXITCODE) - nothing staged" }

$dll = "$RepoDir\src\TechDiscInput.Il2Cpp\bin\Release\net6.0\TechDiscInput.Il2Cpp.dll"
if (-not (Test-Path $dll)) { throw "build produced no $dll" }

# What the build stamped, read back out of the dll rather than from what was asked for: this is
# the string the game logs at Awake and the string tools\mod.cmd status reports, so saying it
# here is saying what the staged file actually carries.
$Stamped = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($dll).ProductVersion
if ($ModVersion -and $Stamped -ne $ModVersion) {
    throw "the plugin built as '$Stamped' but this build asked for '$ModVersion' - the version the dll carries is not the version the build was named for"
}
Write-Host "plugin version: $(if ($Stamped) { $Stamped } else { 'none stamped (no git in reach, so the project Version was used)' })"

# The release gate on this repo's own dll: every UnityEngine and Assembly-CSharp member the built
# plugin asks for must be one the installed game's generated interop answers. A member the build did
# not generate throws System.MissingMethodException when the calling method is compiled - before any
# try block - and a patch on a Unity message takes the game's own code down with it, which is how
# Course Studio's plugin stopped a thrown disc from landing. The reader is the pinned loader's
# InteropAudit.ps1, run through tools\interop-audit.ps1.
$audit = Join-Path $PSScriptRoot 'interop-audit.ps1'
if (Test-Path -LiteralPath $audit -PathType Leaf) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File $audit -Dll $dll -RepoDir $RepoDir
    if ($LASTEXITCODE -eq 3) {
        Write-Host 'interop audit skipped: no installed loader to audit against yet (install once, then this gate is real).'
    }
    elseif ($LASTEXITCODE -ne 0) {
        throw "interop audit failed ($LASTEXITCODE): the built plugin asks this build for a member it does not answer. Nothing was staged."
    }
} else {
    Write-Host "no tools\interop-audit.ps1 - the built plugin was not checked against the installed interop"
}

New-Item -ItemType Directory -Force -Path (Join-Path $DeployDir 'BepInEx\plugins') | Out-Null
Copy-Item $dll (Join-Path $DeployDir 'BepInEx\plugins\TechDiscInput.Il2Cpp.dll') -Force
Write-Host "staged $dll -> $DeployDir\BepInEx\plugins\TechDiscInput.Il2Cpp.dll"

# The tuned flight engine's numbers, next to the plugin: TunedFlight looks for tuned-flight.cfg
# in the folder the plugin's own assembly is in, so staging it here is what makes an empty
# TechDisc.TunedFlightFile find a tuning in a deployed or installed game. It is copied only when
# the fit has been run; the flight selection is not TunedBaseGameEngine by default either way,
# and a game that never selects that engine reads nothing from this file.
$tuning = "$RepoDir\analysis\tuned-physics\tuned-flight.cfg"
if (Test-Path $tuning) {
    Copy-Item $tuning (Join-Path $DeployDir 'BepInEx\plugins\tuned-flight.cfg') -Force
    Write-Host "staged $tuning -> $DeployDir\BepInEx\plugins\tuned-flight.cfg"
} else {
    Write-Host "no $tuning - dotnet run --project src\TechDiscPhysics -- fit writes it; TechDisc.TunedFlight would find nothing to apply"
}

# The roster's tuning, under its own name: analysis\tuned-physics\tuned-flight-all-discs.cfg is
# the file plans\tuned-flight-every-disc.md ships - class tables, the law, and a header per disc -
# and it is the one the acceptance round was thrown with. It is staged beside the older file rather
# than over it, because the older file is what round 6's accepted numbers are read from; a game is
# told to play on this one by naming it in TechDisc.TunedFlightFile.
$roster = "$RepoDir\analysis\tuned-physics\tuned-flight-all-discs.cfg"
if (Test-Path $roster) {
    Copy-Item $roster (Join-Path $DeployDir 'BepInEx\plugins\tuned-flight-all-discs.cfg') -Force
    Write-Host "staged $roster -> $DeployDir\BepInEx\plugins\tuned-flight-all-discs.cfg"
    Write-Host '        TechDisc.TunedFlightFile = tuned-flight-all-discs.cfg plays the roster on it'
} else {
    Write-Host "no $roster - tools\acceptance\all-discs.py and the fit write it"
}
Write-Host ''
Write-Host 'Next: tools\install-mod.ps1 -GameDir "<Disc Golf Masters install>"'
Write-Host '      (it detects the IL2CPP build by GameAssembly.dll and uses this deploy folder)'
