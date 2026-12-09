<#
.SYNOPSIS
    The mod's version string - 0.1.16+ca6fca8a - worked out from git rather than typed by hand.

.DESCRIPTION
    One place writes the scheme, so the setup program, the plugin it carries and
    tools\mod.cmd status cannot name the same build three ways.

    The scheme:

      base    the newest release tag reachable from HEAD. `v0.1.0` was the initial release and
              `v0.1.43` the next one cut this way, so the tag gives the three numbers and the
              build number that release handed out.
      build   the base's last number plus the commits since that tag, which is what makes the
              last number go up by itself: one commit, one build number. A tag cut at the next
              release (v0.1.16, v0.2.0) starts the count from the number that release is named
              for, so the number never goes backwards.
      hash    the first 8 characters of HEAD's commit hash, after a '+', so a version read in a
              game log or in Add/Remove Programs names the commit the build came from.
      dirty   '-dirty' while tracked files are edited but not committed: the hash then names a
              commit the built files do not match, and saying so is the whole point. Untracked
              files are left out - the scratch this repo keeps untracked is not a version.

    With no tag in reach, or no git at all (a source zip, a build from outside a repo), the base
    is the plugin project's <Version> tag and the build number is the repo's whole commit count,
    so the last number still climbs commit by commit.

    Get-ModVersion answers an object with the parts in it: Full (0.1.16+ca6fca8a), Numeric
    (0.1.16), Build, CommitsSinceBase, Hash, Dirty, Tag, Source.

.NOTES
    This is a module, not a script to run: Import-Module it for the function, or run
    tools\mod-version.cmd (which runs tools\mod-version.ps1, which imports this) for the string.
    A script dot-sourced into another script shares that script's scope, so a param block at the
    top of one writes its defaults over the caller's own variables - tools\build-installer.ps1's
    $RepoDir among them, which is how a dot-sourced helper made that script stage a payload into
    an empty path. A module has a scope of its own, so the functions live here.
#>

$ErrorActionPreference = 'Stop'

# git answers, or nothing at all: a machine without git, or a folder that is not a repo, is a
# build that falls back to the project's own <Version>, not a build that fails.
function Git-Text {
    param([string]$RepoDir, [string[]]$GitArgs)
    try {
        $out = & git -C $RepoDir @GitArgs 2>$null
        if ($LASTEXITCODE -ne 0) { return $null }
        return (($out | Out-String).Trim())
    } catch { return $null }
}

# The fallback base, and the number a build with no tag starts from: the plugin project's
# <Version> tag, which holds the initial release's 0.1.0.
function ModVersion-ProjectBase([string]$RepoDir) {
    $proj = Join-Path $RepoDir 'src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj'
    if (-not (Test-Path $proj)) { return '0.1.0' }
    $hit = Select-String -Path $proj -Pattern '<Version>([^<]+)</Version>' | Select-Object -First 1
    if (-not $hit) { return '0.1.0' }
    return $hit.Matches[0].Groups[1].Value.Trim()
}

function ModVersion-ParseTriple([string]$Text) {
    if ($Text -match '^v?(\d+)\.(\d+)(?:\.(\d+))?$') {
        $build = 0
        if ($Matches[3]) { $build = [int]$Matches[3] }
        return [pscustomobject]@{ Major = [int]$Matches[1]; Minor = [int]$Matches[2]; Build = $build }
    }
    return $null
}

function Get-ModVersion {
    [CmdletBinding()]
    param([string]$RepoDir = (Split-Path -Parent $PSScriptRoot))

    if (-not $RepoDir) { $RepoDir = Split-Path -Parent $PSScriptRoot }
    $RepoDir = (Resolve-Path $RepoDir).Path

    $head = Git-Text $RepoDir @('rev-parse', 'HEAD')
    $hash = if ($head) { $head.Substring(0, [Math]::Min(8, $head.Length)).ToLowerInvariant() } else { '' }

    $tag = Git-Text $RepoDir @('describe', '--tags', '--abbrev=0', 'HEAD')
    $base = if ($tag) { ModVersion-ParseTriple $tag } else { $null }
    if ($base) {
        $source = "release tag $tag"
        # the commits the release handed out are behind it, so they are not builds
        $since = Git-Text $RepoDir @('rev-list', '--count', "$tag..HEAD")
    } else {
        $base = ModVersion-ParseTriple (ModVersion-ProjectBase $RepoDir)
        if (-not $base) { $base = [pscustomobject]@{ Major = 0; Minor = 1; Build = 0 } }
        $source = "no release tag in reach - the plugin project's Version and the whole commit count"
        $since = Git-Text $RepoDir @('rev-list', '--count', 'HEAD')
    }
    if ($null -eq $since) { $since = '0' }

    $build = $base.Build + [int]$since
    $numeric = "$($base.Major).$($base.Minor).$build"
    $full = $numeric
    if ($hash) { $full = "$full+$hash" }

    # tracked edits only: an untracked scratch file is not a build that disagrees with its hash
    $porcelain = Git-Text $RepoDir 'status','--porcelain','--untracked-files=no'
    $dirty = -not [string]::IsNullOrEmpty($porcelain)
    if ($dirty) { $full = "$full-dirty" }

    return [pscustomobject]@{
        Full            = $full
        Numeric         = $numeric
        Build           = $build
        CommitsSinceBase = [int]$since
        Hash            = $hash
        Dirty           = $dirty
        Tag             = $tag
        Source          = $source
        RepoDir         = $RepoDir
    }
}

# Only the version itself is exported; the helpers above stay inside the module, which also keeps
# PowerShell's verb warning off - they are named for what they read, not for a customer's cmdlet.
Export-ModuleMember -Function Get-ModVersion
