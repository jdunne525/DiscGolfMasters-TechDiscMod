# Removes the TechDiscInput install from a game folder: deletes only the two files
# install-mod.ps1 added (and only if they are ours).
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
#
# [CmdletBinding] is not decoration: without it PowerShell reads an unknown -DryRu as an
# ordinary argument and deletes the files anyway.

[CmdletBinding()]
param(
    [string]$GameDir,
    [string]$RepoDir = '',
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'dgm-paths.ps1')

# $PSScriptRoot is not set yet when a parameter default is evaluated in an advanced
# function, so the repo is named here rather than in the default.
if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }

$GameDir = Find-DgmInstallDir -Chosen $GameDir
if (-not $GameDir) { throw 'Pass -GameDir <folder containing the game>.' }

$ini   = DgmPath $GameDir 'doorstop_config.ini'
$shim  = DgmPath $GameDir 'winhttp.dll'

if (Test-Path $ini) {
    if ((Get-Content $ini -Raw) -match [regex]::Escape($DgmDoorstopMarker)) {
        if ($DryRun) {
            $what = "would delete $ini"
            if (Test-Path $shim) { $what += " and $shim" }
            Write-Host $what
            Write-Host 'nothing else: this is the whole install in a game folder.'
            return
        }
        Remove-Item $ini -Force
        Write-Host "removed $ini"
        if (Test-Path $shim) {
            Remove-Item $shim -Force
            Write-Host "removed $shim"
        }
    }
    else {
        Write-Warning "$ini is not ours (no marker) - left alone. Remove it manually if you installed a mod framework by hand."
    }
}
else {
    Write-Host "no doorstop_config.ini in $GameDir - nothing to do."
}

$DeployDir = Resolve-DgmDeployDir -GameDir $GameDir -RepoDir $RepoDir
Write-Host "BepInEx and the plugin stay in $DeployDir - delete that folder too if you want it gone."
Write-Host "An install made by TechDiscMod-Setup.exe is removed by that setup program's own Uninstall,"
Write-Host "which takes out every file it put down."
