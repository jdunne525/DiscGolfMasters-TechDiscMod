<#
.SYNOPSIS
    Prints the mod's version string - e.g. 0.1.16+ca6fca8a - and checks how it is worked out.

.DESCRIPTION
    The scheme, and what each part of the answer means, is in tools\mod-version.psm1, the module
    this runs. Nothing here decides a version: this is the command line over that module.

    Run it:
        tools\mod-version.cmd              the string, e.g. 0.1.16+ca6fca8a
        tools\mod-version.cmd -show        the string and the parts it came from
        tools\mod-version.cmd -selftest    the scheme, checked on throwaway repos

    The plugin's build asks for the string through a file rather than through standard output,
    because the MSBuild Exec task on this SDK cannot capture a command's output into a property;
    the StampModVersion target of src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj reads that
    file. That is what -PropertyValue and -OutFile are for.

.NOTES
    tools\build-installer.ps1 imports the module itself (a dot-sourced script would have written
    this script's parameter defaults over its own variables) and hands the same string to the
    plugin build and to Inno Setup.
#>
[CmdletBinding()]
param(
    [string]$RepoDir = '',
    [switch]$PropertyValue,
    [string]$OutFile = '',
    [switch]$Show,
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
Import-Module (Join-Path $PSScriptRoot 'mod-version.psm1') -Force -Verbose:$false

# git's newest commit, for the checks below that compare what Get-ModVersion answered against git
# itself. The module keeps its own git helper to itself and exports only the version.
function Repo-Head([string]$RepoDir) {
    $out = & git -C $RepoDir rev-parse HEAD 2>$null
    if ($LASTEXITCODE -ne 0) { return '' }
    return (($out | Out-String).Trim())
}

if ($SelfTest) {
    $passed = 0
    $failed = 0
    $fails = @()
    function Check([string]$what, [bool]$ok, [string]$detail = '') {
        if ($ok) { $script:passed++; Write-Host "  ok   $what" }
        else { $script:failed++; $script:fails += "$what  ($detail)"; Write-Host "  FAIL $what  $detail" }
    }

    $tmp = Join-Path $env:TEMP ('techdisc-mod-version-' + [guid]::NewGuid().ToString('n'))
    New-Item -ItemType Directory -Force -Path $tmp | Out-Null
    try {
        # --template= keeps this repo's .git/hooks empty: a machine whose init.templatedir
        # points at somebody's SCM hooks would otherwise run them on every commit here.
        & git -C $tmp init -q --template= | Out-Null
        & git -C $tmp config user.email 'selftest@example.invalid' | Out-Null
        & git -C $tmp config user.name 'selftest' | Out-Null
        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'one' -Encoding ASCII
        & git -C $tmp add f.txt | Out-Null
        & git -C $tmp commit -q -m 'release' | Out-Null
        & git -C $tmp tag v0.1.0 | Out-Null

        $v0 = Get-ModVersion -RepoDir $tmp
        $head0 = Repo-Head $tmp
        Check 'the release tag commit answers the release version itself' ($v0.Numeric -eq '0.1.0') $v0.Numeric
        Check 'and carries the release commit hash after the plus' ($v0.Full -eq "0.1.0+$($v0.Hash)") $v0.Full
        Check 'the hash is 8 characters of the commit' ($v0.Hash -eq $head0.Substring(0, 8).ToLowerInvariant()) $v0.Hash
        Check 'a committed tree says nothing about being dirty' (-not $v0.Dirty) $v0.Full

        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'two' -Encoding ASCII
        & git -C $tmp add f.txt | Out-Null
        & git -C $tmp commit -q -m 'one' | Out-Null
        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'three' -Encoding ASCII
        & git -C $tmp add f.txt | Out-Null
        & git -C $tmp commit -q -m 'two' | Out-Null

        $v2 = Get-ModVersion -RepoDir $tmp
        $head2 = Repo-Head $tmp
        Check 'two commits after the release put 2 on the end, by itself' ($v2.Numeric -eq '0.1.2') $v2.Numeric
        Check 'the string is numeric, plus, hash' ($v2.Full -eq "0.1.2+$($v2.Hash)") $v2.Full
        Check 'the hash is the newest commit, 8 characters' ($v2.Hash.Length -eq 8 -and $v2.Hash -eq $head2.Substring(0, 8).ToLowerInvariant()) $v2.Hash
        Check 'the whole string reads as version plus hash' ($v2.Full -match '^\d+\.\d+\.\d+\+[0-9a-f]{8}$') $v2.Full

        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'edited, not committed' -Encoding ASCII
        $vd = Get-ModVersion -RepoDir $tmp
        Check 'an edit that is not committed says so at the end' ($vd.Full -like '*-dirty') $vd.Full
        Check 'and the number is still the same number' ($vd.Numeric -eq '0.1.2') $vd.Numeric
        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'three' -Encoding ASCII
        Set-Content -Path (Join-Path $tmp 'scratch.txt') -Value 'never committed' -Encoding ASCII
        $vu = Get-ModVersion -RepoDir $tmp
        Check 'a file no commit holds and no tracked file changed is not called dirty' (-not $vu.Dirty) $vu.Full

        # a release tag that already carries a build number continues from it, not from 0
        & git -C $tmp tag v0.1.7 | Out-Null
        $v7 = Get-ModVersion -RepoDir $tmp
        Check 'a tag named for build 7 answers build 7 at that commit' ($v7.Numeric -eq '0.1.7') $v7.Numeric
        Set-Content -Path (Join-Path $tmp 'f.txt') -Value 'four' -Encoding ASCII
        & git -C $tmp add f.txt | Out-Null
        & git -C $tmp commit -q -m 'three' | Out-Null
        $v8 = Get-ModVersion -RepoDir $tmp
        Check 'the commit after that tag is build 8, so the number only climbs' ($v8.Numeric -eq '0.1.8') $v8.Numeric
        Check 'and it is still one build number per commit' ($v8.Build -eq $v7.Build + 1) "$($v7.Build) -> $($v8.Build)"

        # a repo with no release tag falls back to the project base and the whole commit count
        $bare = Join-Path $env:TEMP ('techdisc-mod-version-bare-' + [guid]::NewGuid().ToString('n'))
        New-Item -ItemType Directory -Force -Path $bare | Out-Null
        try {
            & git -C $bare init -q --template= | Out-Null
            & git -C $bare config user.email 'selftest@example.invalid' | Out-Null
            & git -C $bare config user.name 'selftest' | Out-Null
            Set-Content -Path (Join-Path $bare 'f.txt') -Value 'one' -Encoding ASCII
            & git -C $bare add f.txt | Out-Null
            & git -C $bare commit -q -m 'one' | Out-Null
            Set-Content -Path (Join-Path $bare 'f.txt') -Value 'two' -Encoding ASCII
            & git -C $bare add f.txt | Out-Null
            & git -C $bare commit -q -m 'two' | Out-Null
            Set-Content -Path (Join-Path $bare 'f.txt') -Value 'three' -Encoding ASCII
            & git -C $bare add f.txt | Out-Null
            & git -C $bare commit -q -m 'three' | Out-Null
            $vb = Get-ModVersion -RepoDir $bare
            Check 'a folder with no release tag still answers a version' ($vb.Full -match '^\d+\.\d+\.\d+\+[0-9a-f]{8}$') $vb.Full
            Check 'its base is the plugin project Version' ($vb.Numeric.StartsWith('0.1.')) $vb.Numeric
            Check 'and its build number is the commit count' ($vb.Numeric -eq '0.1.3') $vb.Numeric
        } finally { Remove-Item $bare -Recurse -Force -ErrorAction SilentlyContinue }

        # this repo, which is the answer that actually gets stamped
        $vr = Get-ModVersion
        Check 'this repo answers a version in that shape' ($vr.Full -match '^\d+\.\d+\.\d+\+[0-9a-f]{8}(-dirty)?$') $vr.Full
        Check 'this repo is read from its release tag' ($vr.Tag -match '^v?\d+\.\d+') $vr.Tag
    } finally { Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue }

    Write-Host ''
    if ($failed) { foreach ($f in $fails) { Write-Host "  FAILED: $f" } }
    Write-Host "== $passed passed, $failed failed =="
    exit ([int][bool]$failed)
}

$v = Get-ModVersion -RepoDir $RepoDir

# The plugin's build asks for the string through a file rather than through standard output:
# the MSBuild Exec task on this SDK cannot capture a command's output into a property, so the
# StampModVersion target reads this file instead. See src\TechDiscInput.Il2Cpp\TechDiscInput.Il2Cpp.csproj.
if ($OutFile) { Set-Content -Path $OutFile -Value $v.Full -Encoding ASCII }
if ($PropertyValue) { Write-Output $v.Full; exit 0 }

if (-not $Show) {
    Write-Output $v.Full
    exit 0
}

Write-Host "version: $($v.Full)"
Write-Host "  numeric: $($v.Numeric)   (build $($v.Build))"
Write-Host "  base:    $($v.Source), $($v.CommitsSinceBase) commit(s) since"
Write-Host "  commit:  $(if ($v.Hash) { $v.Hash } else { 'no git, so no commit hash' })"
Write-Host "  tree:    $(if ($v.Dirty) { 'edited and not committed - the hash does not describe this build' } else { 'committed' })"
exit 0
