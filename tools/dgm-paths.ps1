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
#
# The file also answers "whose are the two files in the game folder", because uninstall and
# status have to say so and say it the same way: an ini carrying the marker below owns the
# winhttp.dll beside it, and a winhttp.dll with no ini beside it - the state an uninstall that
# could not delete the loader left behind - is claimed only on two witnesses, that the file is a
# doorstop loader and that this mod's files are here for this game. Get-DgmGameFolderState reads
# the folder in one place so the command line and the panel cannot describe it differently.

$DgmSteamAppId = '2819400'
$DgmExeName = 'Disc Golf Masters.exe'
$DgmFolderNames = @('Disc Golf Masters')
$DgmShimName = 'winhttp.dll'
$DgmPluginName = 'TechDiscInput.Il2Cpp.dll'
# The game's process name without the extension: a running game maps the shim it loaded, and
# that is what makes winhttp.dll undeletable.
$DgmProcessName = 'Disc Golf Masters'

# The line every doorstop_config.ini this mod writes starts with. install-mod.ps1 and the
# installer write their own tail after it, so ownership is decided on the prefix: an ini
# without it is somebody else's mod framework and this repo leaves it alone.
$DgmDoorstopMarker = '# TechDiscInput doorstop config'

# The line the shared mod loader's ini starts with. The loader is its own repo
# (DiscGolfMasters_ModLoader) and both mods load through it, so an ini carrying this marker names a
# loader either mod brought in - and where it points is where this mod's plugin loads from.
$DgmLoaderMarker = '# Disc Golf Masters mod loader doorstop config'

# The files this mod writes into BepInEx\plugins. BepInEx loads every plugin dll in that folder,
# subfolders included, so a folder holding a dll that is not one of these is another mod loading
# through this mod's loader - Course Studio's CustomCourseLoader does exactly that on purpose,
# installing itself into this mod's BepInEx when this mod installed the loader first. Status and
# uninstall say that instead of calling the plugin folder this mod's own, and nothing of that
# mod's is ever deleted here.
$DgmOwnPluginFiles = @($DgmPluginName, 'tuned-flight.cfg', 'tuned-flight-all-discs.cfg')

# The plugin dlls in a deploy folder that are not this mod's, each with the folder BepInEx loads
# it from. A folder read as empty, unreadable or missing answers none rather than throwing: a
# status line is not allowed to fail because a plugin folder could not be listed.
function Get-DgmForeignPluginDlls([string]$DeployDir) {
    if ([string]::IsNullOrEmpty($DeployDir)) { return @() }
    $plugins = DgmPath $DeployDir 'BepInEx\plugins'
    if (-not (Test-Path -LiteralPath $plugins)) { return @() }
    $own = @($DgmOwnPluginFiles | ForEach-Object { $_.ToLowerInvariant() })
    $found = @()
    foreach ($file in @(Get-ChildItem -LiteralPath $plugins -Filter '*.dll' -File -Recurse -ErrorAction SilentlyContinue)) {
        if ($own -contains $file.Name.ToLowerInvariant()) { continue }
        $found += [pscustomobject]@{
            Path     = $file.FullName
            File     = $file.Name
            Plugin   = [System.IO.Path]::GetFileNameWithoutExtension($file.Name)
            Folder   = $file.Directory.FullName
            # a plugin of its own brings a folder of its own: the dll, its courses and its maps
            InFolder = ($file.Directory.FullName.TrimEnd('\').ToLowerInvariant() -ne $plugins.ToLowerInvariant())
        }
    }
    return $found
}

# The names a person recognizes: a plugin standing in a folder of its own is named by that folder,
# because that folder is where its data lives, and a loose dll is named by its own file.
function Format-DgmForeignPlugins([object[]]$Dlls) {
    $names = @($Dlls | ForEach-Object { if ($_.InFolder) { Split-Path -Leaf $_.Folder } else { $_.File } }) |
        Where-Object { $_ } | Select-Object -Unique
    return ($names -join ', ')
}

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

# A path as an absolute one, resolved against where PowerShell stands rather than where the process
# started - Windows PowerShell keeps those two apart, and `.Provider.Path` answers nothing for a plain
# location. A folder handed in relative is otherwise joined into copies as a relative string, and a
# file's own full path minus that relative prefix names a tail that is not a tail: one install wrote
# BepInEx\core\cMod\_sandbox\deploy-il2cpp\... into a real loader that way.
function Resolve-DgmAbsPath([string]$Path) {
    if ([string]::IsNullOrEmpty($Path)) { return '' }
    try {
        if ([System.IO.Path]::IsPathRooted($Path)) { return [System.IO.Path]::GetFullPath($Path) }
        $here = (Get-Location -PSProvider FileSystem).Path
        if (-not $here) { $here = [System.IO.Directory]::GetCurrentDirectory() }
        return [System.IO.Path]::GetFullPath((DgmPath $here $Path))
    } catch {
        return $Path
    }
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

# ---- whose winhttp.dll is this, and is the game folder half-uninstalled ------------------

# The loader shim is a copy of doorstop's own winhttp.dll, so it carries doorstop's strings and
# no marker of ours: ownership of the two game-folder files is decided on the ini's marker line
# (the marker above), and winhttp.dll is only ever ours because the ini next to it is ours.
#
# An uninstall that could not delete the shim - a running game holds a dll it has loaded - is
# the one way a game folder ends up with winhttp.dll and no doorstop_config.ini, and the ini is
# what said the shim was ours. Refusing to touch that leftover is what made it permanent: the
# mod reads as fully uninstalled while the game folder still holds a loader. So the leftover is
# claimed on two witnesses instead of the marker:
#   1. the file is a doorstop loader, not the Windows winhttp library the game could ship,
#      told by doorstop's own strings in the file's bytes;
#   2. this mod's files are here for this game (Test-DgmModFilesForGame).
# Both, or nothing is deleted.

# 'doorstop' when the bytes carry doorstop's loader strings, 'not-doorstop' when they do not,
# 'unreadable' when the file cannot be read at all - which is what a file some process holds
# exclusively answers, and the file uninstall then fails to delete - and 'absent' when there is
# no such file. Reading is done with the share flags a mapped image allows; nothing here writes.
function Get-DgmShimContent([string]$Path) {
    if ([string]::IsNullOrEmpty($Path) -or (-not (Test-Path -LiteralPath $Path))) { return 'absent' }
    try {
        $share = [System.IO.FileShare]::Read -bor [System.IO.FileShare]::Write -bor [System.IO.FileShare]::Delete
        $fs = [System.IO.File]::Open($Path, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, $share)
        try {
            $bytes = New-Object byte[] $fs.Length
            $read = $fs.Read($bytes, 0, $bytes.Length)
            $text = [System.Text.Encoding]::ASCII.GetString($bytes, 0, $read)
        } finally { $fs.Dispose() }
        # doorstop's shim names the loader dll it hands the process to and its own entry point;
        # the Windows winhttp library names neither, and a game's own winhttp.dll is that library.
        if ($text.Contains('doorstop.dll') -or $text.Contains('Doorstop.Entrypoint')) { return 'doorstop' }
        return 'not-doorstop'
    } catch {
        return 'unreadable'
    }
}

# Evidence that this mod was put in place for this game folder, for when the ini that said so is
# gone: the plugin in a BepInEx inside the game (a mod folder chosen inside the game), the panel
# folder the setup program installs there, the mod's own folder recording that it wired this
# game, or the deploy folder these scripts resolve to holding this mod's plugin.
function Test-DgmModFilesForGame([string]$GameDir, [string]$DeployDir) {
    if (-not [string]::IsNullOrEmpty($GameDir)) {
        if (Test-Path (DgmPath $GameDir ('BepInEx\plugins\' + $DgmPluginName))) { return $true }
        if (Test-Path (DgmPath $GameDir 'TechDiscMod')) { return $true }
        $modHome = Find-DgmModHomeDir
        if ($modHome) {
            $wired = Get-DgmRecordedGameDir
            if ($wired -and ($wired -eq $GameDir)) { return $true }
        }
    }
    if (-not [string]::IsNullOrEmpty($DeployDir)) {
        if (Test-Path (DgmPath $DeployDir ('BepInEx\plugins\' + $DgmPluginName))) { return $true }
    }
    return $false
}

# Is a winhttp.dll read like this the loader this mod installs? 'doorstop' is its own strings;
# 'unreadable' is the loader a running game holds exclusively, which is the same file and the one
# uninstall has to attempt. Anything else - the Windows library Steam put back after a verify - is
# the game's own file and never this mod's to delete.
function Get-DgmLoaderIsOurs([string]$ShimContent) {
    return ($ShimContent -eq 'doorstop') -or ($ShimContent -eq 'unreadable')
}

# What the two witnesses answer about a winhttp.dll in a game folder. Pure, so the rule can be
# checked without anyone's install:
#   'ours'          the ini beside it carries this mod's marker - the normal installed case
#   'ours-leftover' no ini of ours, but a doorstop loader and this mod's files: the shim an
#                   uninstall could not delete, which uninstall is still allowed to take out
#   'not-ours'      an ini that is not ours is in the folder - somebody else's mod framework,
#                   whose loader and config both stay exactly as they are
#   'ours-ini-only' our ini beside a winhttp.dll that is not a loader: a Steam verify or a game
#                   update put its own winhttp.dll back over the shim. The config is ours to
#                   remove; the library beside it belongs to the game and stays.
#   'not-doorstop'  a winhttp.dll that is not a doorstop loader, so not ours to delete
#   'unknown'       a loader with nothing saying it came from this mod
function Get-DgmShimClaim {
    param([bool]$IniPresent, [bool]$IniIsOurs, [string]$ShimContent, [bool]$ModFilesSeen)
    if ($IniPresent) {
        if (-not $IniIsOurs) { return 'not-ours' }
        if (($ShimContent -ne 'absent') -and (-not (Get-DgmLoaderIsOurs $ShimContent))) { return 'ours-ini-only' }
        return 'ours'
    }
    if ($ShimContent -eq 'absent') { return 'none' }
    if ($ShimContent -eq 'not-doorstop') { return 'not-doorstop' }
    # a file no process will let us read is the file uninstall cannot delete; the witnesses still
    # say whose it is, and attempting it is what turns "left over" into a named failure.
    if ($ModFilesSeen) { return 'ours-leftover' }
    return 'unknown'
}

# The game folder's two files, read in one place so status, uninstall and the panel all describe
# the same folder. Installed is both files of ours; ShimLeftBehind is the half-uninstalled state -
# nothing loads, because the ini that names the loader is gone, but the loader is still there.
function Get-DgmGameFolderState {
    param([string]$GameDir, [string]$DeployDir)

    $ini = DgmPath $GameDir 'doorstop_config.ini'
    $shim = DgmPath $GameDir $DgmShimName
    $iniPresent = -not [string]::IsNullOrEmpty($ini) -and (Test-Path -LiteralPath $ini)
    $iniText = $null
    if ($iniPresent) { $iniText = Get-Content -LiteralPath $ini -Raw -ErrorAction SilentlyContinue }
    $iniIsOurs = ($iniText -ne $null) -and $iniText.Contains($DgmDoorstopMarker)
    # The shared mod loader's ini is not this mod's file to delete, but it is the switch this mod
    # loads under: whichever mod brought the loader, the game loads both plugins through it. Status
    # says "installed" for it, and uninstall hands it to the loader rather than calling it somebody
    # else's framework.
    $iniIsLoader = ($iniText -ne $null) -and $iniText.Contains($DgmLoaderMarker)
    $shimPresent = -not [string]::IsNullOrEmpty($shim) -and (Test-Path -LiteralPath $shim)
    $content = if ($shimPresent) { Get-DgmShimContent $shim } else { 'absent' }
    $modFiles = Test-DgmModFilesForGame -GameDir $GameDir -DeployDir $DeployDir
    $claim = Get-DgmShimClaim -IniPresent $iniPresent -IniIsOurs ($iniIsOurs -or $iniIsLoader) -ShimContent $content -ModFilesSeen $modFiles

    return [pscustomobject]@{
        GameDir      = $GameDir
        IniPath      = $ini
        IniPresent   = $iniPresent
        IniIsOurs    = $iniIsOurs
        IniIsLoader  = $iniIsLoader
        ShimPath     = $shim
        ShimPresent  = $shimPresent
        ShimContent  = $content
        ModFilesSeen = $modFiles
        ShimClaim    = $claim
        LoaderIsOurs = (Get-DgmLoaderIsOurs $content)
        Installed    = (($iniIsOurs -or $iniIsLoader) -and (Get-DgmLoaderIsOurs $content) -and $modFiles)
        ShimLeftBehind = ($shimPresent -and ($claim -eq 'ours-leftover'))
    }
}

# The game process by name, when it is up. A running game holds the shim it loaded, and
# "could not delete winhttp.dll" means nothing to a person until it says who is holding it.
function Get-DgmGameProcess {
    try {
        $procs = @(Get-Process -Name $DgmProcessName -ErrorAction SilentlyContinue)
        if ($procs.Count -gt 0) { return $procs }
    } catch { }
    return @()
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

# The record of the folder this repo's install last put the loader in. It is written by
# tools\install-mod.ps1 and read back when nothing else answers - which is the moment right after
# both mods were uninstalled: the game folder's ini is gone, and the mod's own folder still holds
# the player's Course Studio data and the setup program. Without the record, an install run from a
# repo checkout answers rule 4 - the repo's own staging folder - and brings a whole loader, core and
# coreclr and a copy of the shim, into a folder whose job is to hold what is staged for an install.
# A record naming a folder that is not there any more answers nothing: it is a folder that was
# deleted, not a folder to go back to.
function Get-DgmModHomeRecordPath([string]$RepoDir) {
    if (-not $RepoDir) { return '' }
    return (DgmPath $RepoDir 'mod-home.txt')
}

function Read-DgmModHomeRecord([string]$RepoDir) {
    $path = Get-DgmModHomeRecordPath $RepoDir
    if (-not $path -or (-not (Test-Path -LiteralPath $path -PathType Leaf))) { return '' }
    $folder = (Get-Content -LiteralPath $path -Raw -ErrorAction SilentlyContinue).Trim()
    if (-not $folder) { return '' }
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { return '' }
    return $folder
}

function Set-DgmModHomeRecord([string]$RepoDir, [string]$DeployDir) {
    $path = Get-DgmModHomeRecordPath $RepoDir
    if (-not $path -or (-not $DeployDir)) { return '' }
    $previous = ''
    if (Test-Path -LiteralPath $path -PathType Leaf) {
        $previous = (Get-Content -LiteralPath $path -Raw -ErrorAction SilentlyContinue).Trim()
    }
    if ($previous -eq $DeployDir) { return $path }
    Set-Content -LiteralPath $path -Value $DeployDir -Encoding ASCII
    return $path
}

# The deploy folder an ini names: target_assembly gives BepInEx\core, coreclr_path gives dotnet, and
# both sit under the deploy folder. The loader the ini names has to be there - an ini an uninstall
# left behind names a loader that has gone, and answering it would aim every command at a folder
# that does not exist.
function Read-DgmDeployFromIni([string]$Text) {
    if ($Text -match '(?m)^\s*target_assembly\s*=\s*(.+?)\s*$') {
        if (Test-Path -LiteralPath $Matches[1] -PathType Leaf) {
            $core = Split-Path -Parent $Matches[1]          # <deploy>\BepInEx\core
            $bep = if ($core) { Split-Path -Parent $core } else { $null }
            $deploy = if ($bep) { Split-Path -Parent $bep } else { $null }
            if ($deploy) { return $deploy }
        }
    }
    if ($Text -match '(?m)^\s*coreclr_path\s*=\s*(.+?)\s*$') {
        if (Test-Path -LiteralPath $Matches[1] -PathType Leaf) {
            $dotnet = Split-Path -Parent $Matches[1]        # <deploy>\dotnet
            $deploy = if ($dotnet) { Split-Path -Parent $dotnet } else { $null }
            if ($deploy) { return $deploy }
        }
    }
    return $null
}

function Resolve-DgmDeployDir {
    param([string]$GameDir, [string]$RepoDir)

    # 1. what the game folder's own ini points at. This is the only true answer, and it covers
    #    both layouts: a setup-program install points at the mod's own folder, an install-mod.ps1
    #    run points at a deploy folder of its own.
    #
    # An ini carrying the mod loader's marker counts too: the loader may sit in a folder this repo
    # did not choose, because the other mod's install brought it. Where the game loads a plugin from
    # is that folder, and answering "not ours" to it would make status, the log and the config point
    # at a staging folder nothing loads from.
    if ($GameDir) {
        $ini = DgmPath $GameDir 'doorstop_config.ini'
        if (Test-Path $ini) {
            $text = Get-Content $ini -Raw -ErrorAction SilentlyContinue
            if ($text -and ($text.Contains($DgmDoorstopMarker) -or $text.Contains($DgmLoaderMarker))) {
                $deploy = Read-DgmDeployFromIni $text
                if ($deploy) { return $deploy }
            }
        }
        # 2. an installer install whose ini was removed: BepInEx is still in the game folder
        if (Test-Path (DgmPath $GameDir 'BepInEx\core\BepInEx.Unity.IL2CPP.dll')) { return $GameDir }
    }

    # 3. a mod folder install whose ini was removed: the loader is in the mod's own folder,
    #    the one holding the TechDiscMod folder these scripts run from
    $modHome = Find-DgmModHomeDir
    if ($modHome) { return $modHome }

    # 3b. the folder this repo's install last used, when nothing above answers. Rule 4 is a staging
    #     folder, not a home: bringing a loader into it writes core, coreclr and the game folder's
    #     ini and shim into a checkout's scratch folder.
    $recorded = Read-DgmModHomeRecord $RepoDir
    if ($recorded) { return $recorded }

    # 4. a repo build: the sandbox deploy folder tools\build-deploy-il2cpp.ps1 fills
    if ($RepoDir) { return (DgmPath $RepoDir '_sandbox\deploy-il2cpp') }
    return $null
}
