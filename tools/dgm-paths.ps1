# dgm-paths.ps1 - where Disc Golf Masters is installed on this machine, and where the mod's
# own files are.
#
# Dot-sourced by install-mod.ps1, uninstall-mod.ps1 and mod.ps1 so all three look for the game
# the same way, and the same way the control panel does (src\TechDiscModGui\ModPaths.cs) and
# the installer does (installer\techdisc-mod.iss): four places asking for a game folder would
# give four different answers.
#
# The order is the order a person would guess: Steam's own records first - the registry entry
# tells us where Steam is, and Steam's library folders list where each game was put - then the
# usual library locations for a machine whose registry says nothing. The shipped build (Steam
# app 2819400) is the only thing looked for: the mod is built for that build.
#
# A folder is only a candidate when it holds the game's exe; the IL2CPP check
# (GameAssembly.dll) is separate, because a folder with the exe and no GameAssembly.dll is a
# build this mod cannot load into, and saying so beats installing into it.
#
# Paths are put together by hand rather than with Join-Path: Join-Path throws
# DriveNotFoundOnPath when a drive letter has no drive behind it, and a Steam library folder
# that was on a drive someone removed is exactly that - which must read as "not there", not as
# an error. Test-Path on such a path answers False, so everything here goes through DgmPath.

$DgmSteamAppId = '2819400'
$DgmExeName = 'Disc Golf Masters.exe'
$DgmFolderNames = @('Disc Golf Masters')

# The line every doorstop_config.ini this mod writes starts with. install-mod.ps1 and the
# installer write their own tail after it, so ownership is decided on the prefix: an ini
# without it is somebody else's mod framework and this repo leaves it alone.
$DgmDoorstopMarker = '# TechDiscInput doorstop config'

function DgmPath([string]$Base, [string]$Tail) {
    if ([string]::IsNullOrEmpty($Base)) { return $null }
    if ([string]::IsNullOrEmpty($Tail)) { return $Base }
    $Base.TrimEnd('\') + '\' + $Tail
}

function Get-DgmSteamInstallPaths {
    $paths = @()
    foreach ($key in @(
        'HKLM:\SOFTWARE\Valve\Steam',
        'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam',
        'HKCU:\SOFTWARE\Valve\Steam'
    )) {
        try {
            $p = (Get-ItemProperty -Path $key -ErrorAction SilentlyContinue).InstallPath
            if ($p) { $paths += $p }
        } catch { }
    }
    return $paths | Where-Object { $_ } | Select-Object -Unique
}

function Get-DgmSteamLibraryPaths([string[]]$SteamInstallPaths) {
    # libraryfolders.vdf lists every library the user has added, one "path" per line. Steam's
    # own appmanifest_<appid>.acf in a library's steamapps folder then names the install
    # folder, which is what survives a folder renamed after install.
    $libs = @()
    foreach ($steam in $SteamInstallPaths) {
        $libs += $steam
        $vdf = DgmPath $steam 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($line in (Get-Content $vdf -ErrorAction SilentlyContinue)) {
                if ($line -match '"path"\s+"([^"]+)"') { $libs += $Matches[1] }
            }
        }
    }
    foreach ($guess in @('C:\SteamLibrary', 'D:\SteamLibrary', 'E:\SteamLibrary', 'F:\SteamLibrary',
                         'C:\Program Files (x86)\Steam')) {
        if (Test-Path (DgmPath $guess 'steamapps')) { $libs += $guess }
    }
    return $libs | Where-Object { $_ } | Select-Object -Unique
}

function Get-DgmInstallDirs([string[]]$SteamLibraryPaths) {
    $dirs = @()
    foreach ($lib in $SteamLibraryPaths) {
        $common = DgmPath $lib 'steamapps\common'
        foreach ($name in $DgmFolderNames) {
            $candidate = DgmPath $common $name
            if (Test-Path (DgmPath $candidate $DgmExeName)) { $dirs += $candidate }
        }
        # the manifest is the record Steam keeps; trust its installdir over the folder name
        $acf = DgmPath $lib ("steamapps\appmanifest_{0}.acf" -f $DgmSteamAppId)
        if (Test-Path $acf) {
            $text = Get-Content $acf -Raw -ErrorAction SilentlyContinue
            if ($text -match '"installdir"\s+"([^"]+)"') {
                $candidate = DgmPath $common $Matches[1]
                if (Test-Path (DgmPath $candidate $DgmExeName)) { $dirs += $candidate }
            }
        }
    }
    return $dirs | Select-Object -Unique
}

function Find-DgmInstalledGameDir {
    # The game folder this script was installed inside: TechDiscMod-Setup.exe puts the tools at
    # <game>\TechDiscMod\tools\, so two levels up is the game. An install standing in the game
    # folder knows where it is, which is why this is tried before Steam's records.
    $dir = $PSScriptRoot
    for ($i = 0; $i -lt 3; $i++) {
        $dir = Split-Path -Parent $dir
        if (-not $dir) { return $null }
        if ((Test-Path (DgmPath $dir $DgmExeName)) -and (Test-Path (DgmPath $dir 'GameAssembly.dll'))) {
            return $dir
        }
    }
    return $null
}

function Find-DgmInstallDir {
    param([string]$Chosen)
    if ($Chosen -and (Test-Path (DgmPath $Chosen $DgmExeName))) {
        return ([System.IO.Path]::GetFullPath($Chosen.TrimEnd('\')))
    }
    $inside = Find-DgmInstalledGameDir
    if ($inside) { return $inside }
    $libs = Get-DgmSteamLibraryPaths (Get-DgmSteamInstallPaths)
    $found = Get-DgmInstallDirs $libs
    if ($found.Count -gt 0) { return $found[0] }
    return $null
}

function Test-DgmIl2Cpp([string]$GameDir) {
    (-not [string]::IsNullOrEmpty($GameDir)) -and (Test-Path (DgmPath $GameDir 'GameAssembly.dll'))
}

# ---- the deploy folder: where BepInEx, the plugin dll, its config and its log live -------

function Resolve-DgmDeployDir {
    param([string]$GameDir, [string]$RepoDir)

    # 1. what the game folder's own ini points at. An install made by the installer has
    #    BepInEx inside the game folder, and this is the only way to see that from outside.
    if ($GameDir) {
        $ini = DgmPath $GameDir 'doorstop_config.ini'
        if (Test-Path $ini) {
            $text = Get-Content $ini -Raw -ErrorAction SilentlyContinue
            if ($text -and $text.Contains($DgmDoorstopMarker)) {
                if ($text -match '(?m)^\s*target_assembly\s*=\s*(.+?)\s*$') {
                    $core = Split-Path -Parent $Matches[1]          # <deploy>\BepInEx\core
                    $bep = if ($core) { Split-Path -Parent $core } else { $null }
                    $deploy = if ($bep) { Split-Path -Parent $bep } else { $null }
                    if ($deploy) { return $deploy }
                }
                if ($text -match '(?m)^\s*coreclr_path\s*=\s*(.+?)\s*$') {
                    $dotnet = Split-Path -Parent $Matches[1]        # <deploy>\dotnet
                    $deploy = if ($dotnet) { Split-Path -Parent $dotnet } else { $null }
                    if ($deploy) { return $deploy }
                }
            }
        }
        # 2. an installer install whose ini was removed: BepInEx is still in the game folder
        if (Test-Path (DgmPath $GameDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')) { return $GameDir }
    }

    # 3. a repo build: the sandbox deploy folder tools\build-deploy-il2cpp.ps1 fills
    if ($RepoDir) { return (DgmPath $RepoDir '_sandbox\deploy-il2cpp') }
    return $null
}
