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
# The mod's own files do not sit in the game folder. TechDiscMod-Setup.exe installs them into a
# folder of the mod's own - C:\Games\DiscGolfMasters_TechDiscMod by default - and gives the game
# winhttp.dll plus a doorstop_config.ini that points at that folder; tools\install-mod.ps1 has
# always done the same with a deploy folder. So the game is looked for in Steam's records, and -
# when these scripts run from inside an installed mod folder - in the game-folder.txt the setup
# program left there, which names the game it wired.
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

# The file TechDiscMod-Setup.exe writes into <mod folder>\TechDiscMod\ naming the game it
# wired. The mod's files are not inside the game folder, so walking up from the tools folder
# cannot find the game, and on a machine whose Steam registry says nothing this file is the
# answer.
$DgmGameRecordName = 'game-folder.txt'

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
    # a mod folder install: the setup program wrote down which game it wired
    $recorded = Get-DgmRecordedGameDir
    if ($recorded) { return $recorded }
    $libs = Get-DgmSteamLibraryPaths (Get-DgmSteamInstallPaths)
    $found = Get-DgmInstallDirs $libs
    if ($found.Count -gt 0) { return $found[0] }
    return $null
}

function Test-DgmIl2Cpp([string]$GameDir) {
    (-not [string]::IsNullOrEmpty($GameDir)) -and (Test-Path (DgmPath $GameDir 'GameAssembly.dll'))
}

function Test-DgmGameDir([string]$Dir) {
    (-not [string]::IsNullOrEmpty($Dir)) -and (Test-Path (DgmPath $Dir $DgmExeName)) -and
        (Test-Path (DgmPath $Dir 'GameAssembly.dll'))
}

# The game folder a record file names: its first non-empty line, when that line is a full path.
# Pure, so it can be checked without anyone's Steam or anyone's install.
function Get-DgmRecordedGameDirText([string]$Text) {
    if ([string]::IsNullOrWhiteSpace($Text)) { return $null }
    $line = ($Text -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ }) |
        Select-Object -First 1
    if (-not $line) { return $null }
    if (-not [System.IO.Path]::IsPathRooted($line)) { return $null }
    try { return [System.IO.Path]::GetFullPath($line.TrimEnd('\', '/')) } catch { return $null }
}

function Get-DgmRecordedGameDir {
    # <mod folder>\TechDiscMod\game-folder.txt, next to the installed panel and these tools.
    # Believed only when the folder it names really is the game: a record left by an install
    # whose game folder is gone is worse than asking Steam.
    $file = DgmPath (Split-Path -Parent $PSScriptRoot) $DgmGameRecordName
    if (-not (Test-Path $file)) { return $null }
    $dir = Get-DgmRecordedGameDirText (Get-Content $file -Raw -ErrorAction SilentlyContinue)
    if (Test-DgmGameDir $dir) { return $dir }
    return $null
}

function Find-DgmModHomeDir {
    # The mod's own folder when this script runs from inside one: tools\ sits in
    # <mod folder>\TechDiscMod\, and the mod folder above it is the one holding BepInEx and
    # dotnet. A repo checkout has no folder of that name, so it answers $null there.
    $modFolder = Split-Path -Parent $PSScriptRoot
    if ((Split-Path -Leaf $modFolder) -ne 'TechDiscMod') { return $null }
    $modHome = Split-Path -Parent $modFolder
    if ($modHome -and (Test-Path (DgmPath $modHome 'BepInEx\core\BepInEx.Unity.IL2CPP.dll'))) {
        return $modHome
    }
    return $null
}

# ---- the deploy folder: where BepInEx, the plugin dll, its config and its log live -------

function Resolve-DgmDeployDir {
    param([string]$GameDir, [string]$RepoDir)

    # 1. what the game folder's own ini points at. This is the only true answer, and it covers
    #    both layouts: a setup-program install points at the mod's own folder, an install-mod.ps1
    #    run points at a deploy folder of its own.
    if ($GameDir) {
        $ini = DgmPath $GameDir 'doorstop_config.ini'
        if (Test-Path $ini) {
            $text = Get-Content $ini -Raw -ErrorAction SilentlyContinue
            if ($text -and $text.Contains($DgmDoorstopMarker)) {
                if ($text -match '(?m)^\s*target_assembly\s*=\s*(.+?)\s*$') {
                    # The loader the ini names has to be there. An ini an uninstall left behind
                    # names a loader that has gone, and answering it would aim every command at
                    # a folder that does not exist.
                    if (Test-Path -LiteralPath $Matches[1] -PathType Leaf) {
                        $core = Split-Path -Parent $Matches[1]          # <deploy>\BepInEx\core
                        $bep = if ($core) { Split-Path -Parent $core } else { $null }
                        $deploy = if ($bep) { Split-Path -Parent $bep } else { $null }
                        if ($deploy) { return $deploy }
                    }
                }
                if ($text -match '(?m)^\s*coreclr_path\s*=\s*(.+?)\s*$') {
                    if (Test-Path -LiteralPath $Matches[1] -PathType Leaf) {
                        $dotnet = Split-Path -Parent $Matches[1]        # <deploy>\dotnet
                        $deploy = if ($dotnet) { Split-Path -Parent $dotnet } else { $null }
                        if ($deploy) { return $deploy }
                    }
                }
            }
        }
        # 2. an installer install whose ini was removed: BepInEx is still in the game folder
        if (Test-Path (DgmPath $GameDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')) { return $GameDir }
    }

    # 3. a mod folder install whose ini was removed: the loader is in the mod's own folder,
    #    the one holding the TechDiscMod folder these scripts run from
    $modHome = Find-DgmModHomeDir
    if ($modHome) { return $modHome }

    # 4. a repo build: the sandbox deploy folder tools\build-deploy-il2cpp.ps1 fills
    if ($RepoDir) { return (DgmPath $RepoDir '_sandbox\deploy-il2cpp') }
    return $null
}
