# Generates the Il2CppInterop proxy assemblies the IL2CPP plugin compiles against.
#
# The shipped Disc Golf Masters is an IL2CPP build: there is no Managed/ folder to
# compile against, so the game's C# shape has to be reconstructed from
# GameAssembly.dll + Disc Golf Masters_Data/il2cpp_data/Metadata/global-metadata.dat.
# Two tools do that:
#
#   Cpp2IL          metadata -> "dummy" managed assemblies   (dump\cpp2il_out)
#   Il2CppInterop   those assemblies -> proxy assemblies      (dump\proxies)
#
# BepInEx generates the same proxies inside the running game from the same metadata,
# which is why the plugin's references bind at runtime. Regenerate this whenever the
# game updates: the plugin is bound to the build its proxies came from.
#
#   powershell -File tools\gen-proxies.ps1
#   powershell -File tools\gen-proxies.ps1 -GameDir "D:\SteamLibrary\steamapps\common\Disc Golf Masters"
#   powershell -File tools\gen-proxies.ps1 -DiffableCs   # also write readable C# to dump\cpp2il_cs
#
# The tools are fetched into _sandbox\tools (local scratch, not in git) and pinned to
# the versions that match BepInEx 6's bundled Il2CppInterop 1.5.3.

param(
    [string]$GameDir = 'G:\Games\steam_joe\steamapps\common\Disc Golf Masters',
    [string]$RepoDir = (Split-Path -Parent $PSScriptRoot),
    [string]$ToolsDir = "$RepoDir\_sandbox\tools",
    [string]$DumpDir = "$RepoDir\_sandbox\dump",
    [string]$OutDir = "$RepoDir\_sandbox\dump\proxies",
    [string]$Cpp2IlOutDir = "$RepoDir\_sandbox\dump\cpp2il_out",
    [string]$DiffableCsDir = "$RepoDir\_sandbox\dump\cpp2il_cs",
    # Cpp2IL release whose output Il2CppInterop 1.5.3 understands
    [string]$Cpp2IlVersion = '2022.1.0-pre-release.21',
    # must match the Il2CppInterop.Runtime BepInEx ships, or the proxies will not bind
    [string]$Il2CppInteropVersion = '1.5.3',
    [switch]$DiffableCs
)

$ErrorActionPreference = 'Stop'

$exe   = Join-Path $GameDir 'Disc Golf Masters.exe'
$ga    = Join-Path $GameDir 'GameAssembly.dll'
$meta  = Join-Path $GameDir 'Disc Golf Masters_Data\il2cpp_data\Metadata\global-metadata.dat'
foreach ($p in @($exe, $ga, $meta)) {
    if (-not (Test-Path $p)) { throw "Not an IL2CPP Disc Golf Masters install: missing $p" }
}

New-Item -ItemType Directory -Force -Path $ToolsDir, $OutDir | Out-Null

# ---- 1. Cpp2IL -------------------------------------------------------------------
$cpp2il = Join-Path $ToolsDir 'cpp2il.exe'
if (-not (Test-Path $cpp2il)) {
    Write-Host "Downloading Cpp2IL $Cpp2IlVersion ..."
    $url = "https://github.com/SamboyCoding/Cpp2IL/releases/download/$Cpp2IlVersion/Cpp2IL-$Cpp2IlVersion-Windows.exe"
    Invoke-WebRequest $url -OutFile $cpp2il
}

Write-Host "Cpp2IL: reconstructing managed assemblies from GameAssembly.dll (a few minutes)"
& $cpp2il --game-path $GameDir --exe-name 'Disc Golf Masters' `
    --output-to $Cpp2IlOutDir --skip-analysis --skip-metadata-txts --disable-registration-prompts
if ($LASTEXITCODE -ne 0) { throw "cpp2il failed ($LASTEXITCODE)" }
if (-not (Test-Path (Join-Path $Cpp2IlOutDir 'Assembly-CSharp.dll'))) {
    throw "cpp2il produced no Assembly-CSharp.dll in $Cpp2IlOutDir"
}

# ---- 2. Il2CppInterop ------------------------------------------------------------
$cli = Join-Path $ToolsDir 'clitool\il2cppinterop.exe'
if (-not (Test-Path $cli)) {
    Write-Host "Installing Il2CppInterop.CLI $Il2CppInteropVersion into $ToolsDir\clitool"
    & dotnet tool install --tool-path (Join-Path $ToolsDir 'clitool') --version $Il2CppInteropVersion Il2CppInterop.CLI | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet tool install failed ($LASTEXITCODE)" }
}

Write-Host "Il2CppInterop: generating proxy assemblies into $OutDir"
& $cli generate --input $Cpp2IlOutDir --output $OutDir --game-assembly $ga --no-xref-cache | Out-Host
if ($LASTEXITCODE -ne 0) { throw "il2cppinterop generate failed ($LASTEXITCODE)" }

$proxy = Join-Path $OutDir 'Assembly-CSharp.dll'
if (-not (Test-Path $proxy)) { throw "no proxy produced for Assembly-CSharp" }
Write-Host "proxies: $((Get-ChildItem $OutDir -Filter *.dll).Count) assemblies, incl. Assembly-CSharp.dll"

# ---- 3. optional: readable C# for reading the game's own code ---------------------
if ($DiffableCs) {
    Write-Host "Cpp2IL: writing diffable C# to $DiffableCsDir (slower, low-memory mode)"
    & $cpp2il --game-path $GameDir --exe-name 'Disc Golf Masters' `
        --output-as diffable-cs --output-to $DiffableCsDir --low-memory-mode
    if ($LASTEXITCODE -ne 0) { throw "cpp2il diffable-cs failed ($LASTEXITCODE)" }
}

Write-Host ''
Write-Host 'Now: tools\build-deploy-il2cpp.ps1'
