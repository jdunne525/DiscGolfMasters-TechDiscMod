# techdisc-token.ps1 - put a TechDisc play token where the mod reads it, and rotate it
# when the old one runs out.
#
#   powershell -File tools\techdisc-token.ps1                     show where it lives and
#                                                                  when the current one dies
#   powershell -File tools\techdisc-token.ps1 -Token "<token>"    store a new one
#   powershell -File tools\techdisc-token.ps1 -FromClipboard      take it from the clipboard
#                                                                  (copy it in the TechDisc app)
#   echo "<token>" | powershell -File tools\techdisc-token.ps1 -FromStdin
#   powershell -File tools\techdisc-token.ps1 -Clear              forget it
#
# The token is never printed, only described: its length and a fingerprint, so a log or a
# screenshot cannot leak it. It is a JWT, so its own exp claim is read and reported - that
# is the "it changes every month" notice.
#
# It goes in the game's own data folder, next to the game's PlayerStats files, not in the
# plugin and not in BepInEx\config\com.techdisc.input.cfg:
#
#   %LOCALAPPDATA%\Low\Spinoff Games\Disc Golf Masters\TechDiscInput\play-token.txt
#
# The running plugin watches that file's timestamp and re-reads it, so rotating the token
# needs no restart and no rebuild. The same file is what src\TechDiscReader reads, and
# TECHDISC_PLAY_TOKEN overrides it for tests.

param(
    [string]$Token = '',
    [string]$TokenFile = '',
    [switch]$FromClipboard,
    [switch]$FromStdin,
    [switch]$Clear,
    [switch]$Help
)

$ErrorActionPreference = 'Stop'

function Get-GameDataDir {
    # Unity's persistentDataPath for this game is under LocalLow; GetFolderPath('ApplicationData')
    # is %APPDATA%\Roaming, whose parent is %APPDATA%, so LocalLow is its sibling.
    $local = [Environment]::GetFolderPath('ApplicationData')
    if (-not $local) { return Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'TechDiscInput' }
    $appData = Split-Path -Parent $local.TrimEnd('\')
    return Join-Path $appData 'LocalLow\Spinoff Games\Disc Golf Masters\TechDiscInput'
}

function Get-TokenPath {
    if ($TokenFile) {
        if ([System.IO.Path]::IsPathRooted($TokenFile)) { return $TokenFile }
        # a bare file name means the game's data folder; a path with a separator in it
        # means the current directory, which is what typing one at a prompt means
        if ($TokenFile -match '[\\/]') { return [System.IO.Path]::GetFullPath($TokenFile) }
        return (Join-Path (Get-GameDataDir) $TokenFile)
    }
    return (Join-Path (Get-GameDataDir) 'play-token.txt')
}

function Get-Expiry([string]$t) {
    if (-not $t) { return $null }
    $parts = $t.Trim().Split('.')
    if ($parts.Count -lt 2) { return $null }
    try {
        $b = $parts[1].Replace('-', '+').Replace('_', '/')
        switch ($b.Length % 4) { 2 { $b += '==' } 3 { $b += '=' } 1 { return $null } }
        $json = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($b)) | ConvertFrom-Json
        if ($null -eq $json.exp) { return $null }
        return [DateTimeOffset]::FromUnixTimeSeconds([int64]$json.exp).UtcDateTime
    } catch { return $null }
}

function Get-Fingerprint([string]$t) {
    # the same 31-bit rolling hash as TechDiscTokenStore.Describe, so the fingerprint in
    # the plugin's log line and the one printed here are the same number
    [int64]$h = 0
    foreach ($c in $t.ToCharArray()) { $h = ($h * 31 + [int64][int][char]$c) -band 0x7fffffff }
    '{0} chars, fingerprint {1:x8}' -f $t.Length, $h
}

function Show([string]$t, [string]$where, [string]$path) {
    Write-Host "token file: $path"
    Write-Host "data dir:   $(Get-GameDataDir)"
    $env = [Environment]::GetEnvironmentVariable('TECHDISC_PLAY_TOKEN')
    Write-Host "env var:    TECHDISC_PLAY_TOKEN set: $([bool]$env)   (an env token wins over the file)"
    if ($t) {
        Write-Host "token:      $(Get-Fingerprint $t) from $where"
        $exp = Get-Expiry $t
        if ($exp) {
            $days = ($exp - [DateTime]::UtcNow).TotalDays
            Write-Host ("expires:    {0:yyyy-MM-dd HH:mm:ss}Z  ({1:+0.0;-0.0} days from now, by the token's own exp claim)" -f $exp, $days)
            if ($days -lt 7) { Write-Host "            the API does not refresh tokens - rotate it with -Token, -FromClipboard or -FromStdin" }
        } else {
            Write-Host "expires:    not readable from the token (no exp claim)"
        }
    } else {
        Write-Host 'token:      none. Get a Play token from the TechDisc web or mobile app'
        Write-Host '            (it needs the loadLastThrow permission) and store it here:'
        Write-Host '              powershell -File tools\techdisc-token.ps1 -Token "<token>"'
    }
}

if ($Help) {
    Get-Help $PSCommandPath -Full
    return
}

$path = Get-TokenPath

if ($Clear) {
    if (Test-Path $path) {
        Remove-Item $path -Force
        Write-Host "removed $path"
    } else {
        Write-Host "nothing to remove at $path"
    }
    Show '' 'none' $path
    return
}

$new = $Token
if ($FromClipboard) { $new = (Get-Clipboard -Raw).Trim() }
if ($FromStdin) {
    $line = [Console]::In.ReadToEnd().Trim()
    if ($line) { $new = $line }
}

if ($new) {
    $dir = Split-Path -Parent $path
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    # written through a temp name and moved, so a watcher never reads a half-written token
    $tmp = "$path.writing"
    [System.IO.File]::WriteAllText($tmp, $new.Trim() + "`r`n", (New-Object System.Text.UTF8Encoding $false))
    if (Test-Path $path) { Remove-Item $path -Force }
    Move-Item $tmp $path
    Write-Host "wrote the play token to $path"
    Write-Host "a running plugin re-reads the file when its timestamp changes; no restart needed"
    Show $new 'file' $path
    return
}

# report what is there now: an env token, else the file, else nothing
$envToken = [Environment]::GetEnvironmentVariable('TECHDISC_PLAY_TOKEN')
if ($envToken) {
    Show $envToken.Trim() 'env' $path
} elseif (Test-Path $path) {
    Show ([System.IO.File]::ReadAllText($path).Trim()) 'file' $path
} else {
    Show '' 'none' $path
}
