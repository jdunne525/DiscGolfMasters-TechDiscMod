# interop-audit.ps1 - the release gate: does the built plugin ask this build for a member it
# does not answer?
#
#   tools\interop-audit.ps1 [-Dll <built dll>] [-LoaderRoot <loader folder>] [-Quiet]
#
# BepInEx generates its interop assemblies from the game binary, so the only reference set that
# means anything is the one the installed game produced. A plugin that carries a call to a member
# this build did not generate throws System.MissingMethodException when the calling method is
# compiled - before its try block, so no catch can see it - and a patch on a Unity message then
# takes the game's own code down with it. This is exactly the bug that made Course Studio's plugin
# break the game's throw bookkeeping, so our own build is checked the same way.
#
# The reader is vendor\mod-loader\InteropAudit.ps1 from the pinned mod loader, which needs
# PowerShell 7; this wrapper runs under PowerShell 5.1 and hands the work to pwsh.
# Exit 0 passes, 7 fails, 3 means there is no interop to check against yet.

[CmdletBinding()]
param(
    [string]$Dll = '',
    [string]$LoaderRoot = '',
    [string]$GameDir = '',
    [string]$RepoDir = '',
    [string[]]$Only = @('UnityEngine', 'Assembly-CSharp'),
    [switch]$Quiet
)

$ErrorActionPreference = 'Stop'
if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }

if (-not $Dll) {
    foreach ($candidate in @('bin\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.dll',
                             'bin\Debug\TechDiscInput.Il2Cpp.dll')) {
        $path = Join-Path $RepoDir $candidate
        if (Test-Path -LiteralPath $path -PathType Leaf) { $Dll = $path; break }
    }
    if (-not $Dll) { Write-Host 'nothing built to check: build with tools\build-deploy-il2cpp.ps1 first.'; exit 1 }
}

if (-not $LoaderRoot) {
    $loader = Join-Path $PSScriptRoot 'loader.ps1'
    $args = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $loader, '-Verb', 'path')
    if ($GameDir) { $args += @('-GameDir', $GameDir) }
    $found = (& powershell.exe @args 2>&1 | ForEach-Object { "$_" }) -join "`n"
    if ($LASTEXITCODE -ne 0) {
        Write-Host "no loader root to audit against: $($found.Trim())"
        exit 3
    }
    $LoaderRoot = ($found -split "`r?`n" | Where-Object { $_.Trim() } | Select-Object -Last 1).Trim()
}

$interop = Join-Path $LoaderRoot 'BepInEx\interop'
if (-not (Test-Path -LiteralPath $interop -PathType Container)) {
    Write-Host "no interop folder at $interop; interop assemblies are generated on the game's first run under the loader."
    exit 3
}
if (@(Get-ChildItem -LiteralPath $interop -Filter '*.dll' -File -ErrorAction SilentlyContinue).Count -eq 0) {
    Write-Host "$interop holds no dll yet: run the game once under the loader, then check again."
    exit 3
}

$pwsh = Get-Command pwsh.exe -ErrorAction SilentlyContinue
if (-not $pwsh) {
    Write-Host 'the interop audit needs PowerShell 7 (System.Reflection.Metadata); pwsh.exe was not found.'
    exit 1
}

$audit = Join-Path $RepoDir 'vendor\mod-loader\InteropAudit.ps1'
if (-not (Test-Path -LiteralPath $audit -PathType Leaf)) {
    Write-Host 'vendor\mod-loader\InteropAudit.ps1 is missing: pin it with tools\pin-loader.ps1.'
    exit 1
}

$out = & $pwsh.Source @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $audit,
                       '-PluginDll', $Dll, '-InteropDir', $interop, '-Only', ($Only -join ',')) 2>&1
$text = ($out | ForEach-Object { "$_" }) -join "`n"
$code = $LASTEXITCODE
if (-not $Quiet) { Write-Host $text }
if ($code -eq 0) {
    Write-Host 'OK: this build asks nothing the installed game does not answer.'
    exit 0
}
Write-Host 'Release gate: this build asks the installed game for a member its interop does not answer. Fix the call site or resolve it at runtime; do not ship this dll.'
exit 7
