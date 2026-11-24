# Builds src\TechDiscInput and stages it into the deploy folder that
# install-mod.ps1 points the game at.
#
#   powershell -File tools\build-deploy.ps1
#
# Needs: .NET SDK (dotnet), and the game copy the project compiles against
# (default _sandbox\game; override with -GameDir).

param(
    [string]$RepoDir = (Split-Path -Parent $PSScriptRoot),
    [string]$GameDir = "$RepoDir\_sandbox\game",
    [string]$DeployDir = "$RepoDir\_sandbox\deploy",
    [string]$BepInExZip = ''
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path (Join-Path $DeployDir 'BepInEx\core\BepInEx.dll'))) {
    if (-not $BepInExZip) {
        $BepInExZip = "$RepoDir\_sandbox\bepinex_win_x64.zip"
        if (-not (Test-Path $BepInExZip)) {
            Write-Host 'Downloading BepInEx 5.4.23.6 (win x64)...'
            Invoke-WebRequest 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip' `
                -OutFile $BepInExZip
        }
    }
    New-Item -ItemType Directory -Force -Path $DeployDir | Out-Null
    # Expand-Archive's module does not load on this machine; Windows' bsdtar handles zips
    & "${env:SystemRoot}\System32\tar.exe" -xf $BepInExZip -C $DeployDir
    if ($LASTEXITCODE -ne 0) { throw "tar failed ($LASTEXITCODE) extracting $BepInExZip into $DeployDir" }
    # the zip also drops a shim + config in the deploy root; those belong in the game folder
    Remove-Item (Join-Path $DeployDir 'doorstop_config.ini') -Force -ErrorAction SilentlyContinue
    Remove-Item (Join-Path $DeployDir 'changelog.txt') -Force -ErrorAction SilentlyContinue
}

dotnet build "$RepoDir\src\TechDiscInput\TechDiscInput.csproj" -c Release `
    -p:GameDir="$GameDir" -p:DeployDir="$DeployDir" | Out-Host

$dll = "$RepoDir\src\TechDiscInput\bin\Release\netstandard2.1\TechDiscInput.dll"
if (-not (Test-Path $dll)) { throw "build produced no $dll" }

New-Item -ItemType Directory -Force -Path (Join-Path $DeployDir 'BepInEx\plugins') | Out-Null
Copy-Item $dll (Join-Path $DeployDir 'BepInEx\plugins\TechDiscInput.dll') -Force
Write-Host "staged $dll -> $DeployDir\BepInEx\plugins\TechDiscInput.dll"
