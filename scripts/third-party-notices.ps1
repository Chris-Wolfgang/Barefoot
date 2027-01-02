#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Generates THIRD-PARTY-NOTICES.md for every src/ project from its NuGet dependency closure.

.DESCRIPTION
    For each *.csproj under src/ (or the one given with -Project) runs `nuget-license`
    over the project's full transitive dependency closure - the same policy files and
    tool the License audit workflow uses - keeps the packages that are distributed (see
    below) and renders them as a Markdown table
    (package, version(s), license, copyright, project URL) at
    <project dir>/obj/THIRD-PARTY-NOTICES.md. Directory.Build.props packs that file
    into the package root when it exists, so release.yaml runs this script between
    restore and pack and every shipped package carries the attribution of what it
    actually depends on.

    What counts as distributed is worked out from the project's restored
    project.assets.json, per target framework:
      - The roots are the direct package references that are NOT PrivateAssets="all",
        every referenced project, and every package the SDK references implicitly
        (autoReferenced; Microsoft.AspNetCore.App.Internal.Assets, for one, ships the
        Blazor scripts as static web assets although the SDK marks it private).
      - The dependency graph is walked from those roots. A package reachable only
        through a PrivateAssets="all" reference (analyzers, SourceLink, the design-time
        closure of Microsoft.EntityFrameworkCore.Design) is build-time only and never
        distributed, so it is left out. A package reachable both ways is listed.
      - A package whose only assets are analyzers (it has an analyzers/ folder and no
        compile, runtime, native, resource or content asset) is left out even when a
        distributed package depends on it: nothing of it reaches the output.
    A package nuget-license reports that the assets file does not know is listed, which
    errs on the side of extra attribution.

    The output is deterministic (sorted, no timestamp) so two runs on the same
    restore produce the same file. nuget-license comes from .config/dotnet-tools.json;
    the script runs `dotnet tool restore` first. Projects must be restored.

    A project whose closure nuget-license rejects (a licence outside the allow-list, or a
    repository whose licence policy lives in another tool) gets a ::warning and no notices
    file rather than failing the run: the licence GATE is license-audit.yaml's job, this
    script only renders attribution, and a missing attribution file must not block a
    release. -Strict turns those warnings into a non-zero exit (what license-audit.yaml
    uses on pull requests, so the drift is visible there).

.PARAMETER Project
    One project file to generate for. Default: every *.csproj under src/.

.PARAMETER OutputPath
    Where to write the file. Default: <project dir>/obj/THIRD-PARTY-NOTICES.md. Only
    valid together with -Project.

.PARAMETER PolicyDirectory
    Directory holding allowed-licenses.json, ignored-packages.json,
    url-license-mappings.json and package-overrides.json. Default: .github/license-audit.

.PARAMETER Strict
    Exit 1 when nuget-license fails for any project (default: warn and skip that project).

.EXAMPLE
    pwsh ./scripts/third-party-notices.ps1

.EXAMPLE
    pwsh ./scripts/third-party-notices.ps1 -Project src/My.Lib/My.Lib.csproj -OutputPath ./notices.md
#>
[CmdletBinding()]
param(
    [string]$Project,
    [string]$OutputPath,
    [string]$PolicyDirectory = '.github/license-audit',
    [switch]$Strict
)

$ErrorActionPreference = 'Stop'

function Invoke-MsBuildEval {
    param([string]$Path, [string[]]$Arguments)
    $out = & dotnet msbuild $Path -noLogo -p:Configuration=Release @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "dotnet msbuild evaluation failed for $Path ($($Arguments -join ' ')): $($out -join ' ')" }
    return $out
}

# True when a target entry of project.assets.json has an asset that reaches the build
# output or the consumer: a compile, runtime, native, resource or content file other than
# the empty-folder placeholder _._.
function Test-HasDistributedAsset($Entry) {
    foreach ($group in 'compile', 'runtime', 'native', 'resource', 'runtimeTargets', 'contentFiles') {
        $assets = $Entry[$group]
        if (-not $assets) { continue }
        foreach ($file in $assets.Keys) {
            if (-not "$file".EndsWith('/_._')) { return $true }
        }
    }
    return $false
}

# Works out, from a parsed project.assets.json (ConvertFrom-Json -AsHashtable), which
# packages are distributed. Returns @{ Shipped; Excluded }: two sets of "id/version"
# (case-insensitive) covering every package in every target. See .DESCRIPTION for the rule.
function Get-DistributedPackages([System.Collections.IDictionary]$Assets) {
    $comparer = [System.StringComparer]::OrdinalIgnoreCase
    $shipped = [System.Collections.Generic.HashSet[string]]::new($comparer)
    $all = [System.Collections.Generic.HashSet[string]]::new($comparer)
    $frameworks = $Assets['project']['frameworks']

    foreach ($targetName in $Assets['targets'].Keys) {
        $target = $Assets['targets'][$targetName]

        # A RID-specific target ("net10.0/win-x64") uses the references of its framework.
        $tfm = ("$targetName" -split '/')[0]
        $framework = $null
        foreach ($alias in $frameworks.Keys) {
            if ($alias -ieq $tfm -or "$($frameworks[$alias]['targetAlias'])" -ieq $tfm) { $framework = $frameworks[$alias]; break }
        }
        if (-not $framework -and $frameworks.Count -eq 1) { $framework = @($frameworks.Values)[0] }
        if (-not $framework) { throw "project.assets.json has the target '$targetName' but no matching entry under project.frameworks." }

        # One version per id per target: "Id/Version" -> the entry.
        $byId = [System.Collections.Generic.Dictionary[string, string]]::new($comparer)
        foreach ($key in $target.Keys) {
            $byId[("$key" -split '/')[0]] = $key
            if ($target[$key]['type'] -eq 'package') { [void]$all.Add($key) }
        }

        $queue = [System.Collections.Generic.Queue[string]]::new()
        $references = $framework['dependencies']
        if ($references) {
            foreach ($id in $references.Keys) {
                $reference = $references[$id]
                $private = "$($reference['suppressParent'])".Trim() -ieq 'All'
                if ($private -and -not $reference['autoReferenced']) { continue }
                if ($byId.ContainsKey($id)) { $queue.Enqueue($byId[$id]) }
            }
        }
        # Referenced projects are distributed; their own private references never reach
        # this assets file's dependency lists.
        foreach ($key in $target.Keys) {
            if ($target[$key]['type'] -eq 'project') { $queue.Enqueue($key) }
        }

        $seen = [System.Collections.Generic.HashSet[string]]::new($comparer)
        while ($queue.Count -gt 0) {
            $key = $queue.Dequeue()
            if (-not $seen.Add($key)) { continue }
            $entry = $target[$key]
            if ($entry['type'] -eq 'package') { [void]$shipped.Add($key) }
            $dependencies = $entry['dependencies']
            if (-not $dependencies) { continue }
            foreach ($id in $dependencies.Keys) {
                if ($byId.ContainsKey($id)) { $queue.Enqueue($byId[$id]) }
            }
        }
    }

    # Analyzer-only: an analyzers/ folder and nothing that reaches the output, in every
    # target it appears in. Its dependencies were walked above all the same.
    $libraries = $Assets['libraries']
    foreach ($key in @($shipped)) {
        $files = if ($libraries -and $libraries[$key]) { @($libraries[$key]['files']) } else { @() }
        if (-not ($files | Where-Object { "$_".StartsWith('analyzers/', [System.StringComparison]::OrdinalIgnoreCase) })) { continue }
        $distributed = $false
        foreach ($targetName in $Assets['targets'].Keys) {
            $entry = $Assets['targets'][$targetName][$key]
            if ($entry -and (Test-HasDistributedAsset $entry)) { $distributed = $true; break }
        }
        if (-not $distributed) { [void]$shipped.Remove($key) }
    }

    $excluded = [System.Collections.Generic.HashSet[string]]::new($comparer)
    foreach ($key in $all) { if (-not $shipped.Contains($key)) { [void]$excluded.Add($key) } }
    return @{ Shipped = $shipped; Excluded = $excluded }
}

function Escape-Cell([string]$Text) {
    return (("$Text" -replace '\|', '\|') -replace '\s+', ' ').Trim()
}

# Skipped when the file is dot-sourced, so the functions can be loaded alone (tests).
if ($MyInvocation.InvocationName -eq '.') { return }

if ($OutputPath -and -not $Project) { throw '-OutputPath requires -Project.' }
foreach ($f in 'allowed-licenses.json', 'ignored-packages.json', 'url-license-mappings.json', 'package-overrides.json') {
    if (-not (Test-Path (Join-Path $PolicyDirectory $f))) { throw "Policy file not found: $(Join-Path $PolicyDirectory $f)" }
}

$projects = if ($Project) { @(Get-Item -LiteralPath $Project) }
            else { @(Get-ChildItem -Path src -Recurse -File -Filter *.csproj -ErrorAction SilentlyContinue) }
if ($projects.Count -eq 0) {
    Write-Host 'No src/ projects - nothing to generate.'
    exit 0
}

& dotnet tool restore | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed - is .config/dotnet-tools.json present?' }

$failed = 0
foreach ($proj in $projects) {
    $projDir = Split-Path -Parent $proj.FullName
    $name = [System.IO.Path]::GetFileNameWithoutExtension($proj.Name)
    $target = if ($OutputPath) { $OutputPath } else { Join-Path $projDir 'obj' 'THIRD-PARTY-NOTICES.md' }
    Write-Host "== $name =="

    $assetsFile = (Invoke-MsBuildEval $proj.FullName @('-getProperty:ProjectAssetsFile') | Where-Object { $_ -and "$_".Trim() } | Select-Object -Last 1)
    $assetsFile = "$assetsFile".Trim()
    if (-not $assetsFile) { $assetsFile = Join-Path $projDir 'obj' 'project.assets.json' }
    if (-not (Test-Path -LiteralPath $assetsFile)) {
        $level = if ($Strict) { 'error' } else { 'warning' }
        Write-Host "::${level} file=$($proj.FullName)::$assetsFile not found - restore $name first. No THIRD-PARTY-NOTICES.md for this project."
        $failed++
        continue
    }
    $distribution = Get-DistributedPackages (Get-Content -LiteralPath $assetsFile -Raw | ConvertFrom-Json -AsHashtable)

    $json = & dotnet nuget-license -i $proj.FullName -t `
        -a (Join-Path $PolicyDirectory 'allowed-licenses.json') `
        -ignore (Join-Path $PolicyDirectory 'ignored-packages.json') `
        -mapping (Join-Path $PolicyDirectory 'url-license-mappings.json') `
        -override (Join-Path $PolicyDirectory 'package-overrides.json') `
        -o JsonPretty 2>&1
    if ($LASTEXITCODE -ne 0) {
        $level = if ($Strict) { 'error' } else { 'warning' }
        Write-Host "::${level} file=$($proj.FullName)::nuget-license failed for $name (exit $LASTEXITCODE) - no THIRD-PARTY-NOTICES.md for this project; see the License audit workflow for the licence gate."
        Write-Host ($json -join "`n")
        $failed++
        continue
    }
    $entries = @(($json | Out-String) | ConvertFrom-Json)

    # One row per package + license; versions differ per TFM and are merged.
    $rows = @{}
    foreach ($e in $entries) {
        if ($distribution.Excluded.Contains("$($e.PackageId)/$($e.PackageVersion)")) { continue }
        $key = "$($e.PackageId)|$($e.License)"
        if (-not $rows.ContainsKey($key)) {
            $rows[$key] = [ordered]@{
                Package   = $e.PackageId
                Versions  = [System.Collections.Generic.SortedSet[string]]::new()
                License   = $(if ($e.License) { $e.License } else { 'unknown' })
                Copyright = $e.Copyright
                Url       = $(if ($e.PackageProjectUrl) { $e.PackageProjectUrl } elseif ($e.LicenseUrl) { $e.LicenseUrl } else { '' })
            }
        }
        [void]$rows[$key].Versions.Add("$($e.PackageVersion)")
    }

    $lines = [System.Collections.Generic.List[string]]::new()
    $lines.Add("# Third-party notices - $name")
    $lines.Add('')
    $lines.Add('This package depends on the NuGet packages below (the transitive closure of its distributed')
    $lines.Add('references across every target framework), each distributed under its own license.')
    $lines.Add('Build-time-only packages (analyzers, SourceLink, design-time tools) and everything reachable')
    $lines.Add('only through them are not distributed with this package and are not listed.')
    $lines.Add('Generated by scripts/third-party-notices.ps1 at release time.')
    $lines.Add('')
    if ($rows.Count -eq 0) {
        $lines.Add('This package has no third-party NuGet dependencies.')
    }
    else {
        $lines.Add('| Package | Version(s) | License | Copyright | Project |')
        $lines.Add('|---|---|---|---|---|')
        foreach ($r in ($rows.Values | Sort-Object { $_.Package }, { $_.License })) {
            $url = if ($r.Url) { "<$($r.Url)>" } else { '' }
            $lines.Add("| $(Escape-Cell $r.Package) | $(($r.Versions | ForEach-Object { Escape-Cell $_ }) -join ', ') | $(Escape-Cell $r.License) | $(Escape-Cell $r.Copyright) | $url |")
        }
    }
    $lines.Add('')

    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    [System.IO.File]::WriteAllText($target, ($lines -join "`n"), [System.Text.UTF8Encoding]::new($false))
    Write-Host "   $($rows.Count) package(s) -> $target"
}

if ($failed) {
    Write-Host "$failed project(s) without notices."
    if ($Strict) { exit 1 }
}
exit 0
