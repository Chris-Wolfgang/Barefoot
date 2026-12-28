#!/usr/bin/env pwsh
#Requires -Version 7.6
# 7.6 is the first PowerShell that runs on .NET 10. The script loads the net10.0 build of
# Wolfgang.Barefoot.Core into this process, which on an older PowerShell (.NET 8 or 9) fails with
# "Could not load file or assembly 'System.Runtime, Version=10.0.0.0'" - an error that does not say
# the PowerShell version is the cause.

<#
.SYNOPSIS
    Rewrites the documents that are generated from code.

.DESCRIPTION
    Some documents are written by the code they describe, so they cannot drift from it:

        docs/EXIT-CODES.md   from ExitCodes.ToMarkdown() in Wolfgang.Barefoot.Core
        docs/api/errors.md   from ErrorCodes.ToMarkdown() in Wolfgang.Barefoot.Core

    Each is committed, and a test in Wolfgang.Barefoot.Tests.Architecture (GeneratedDocumentTests)
    fails when the committed file differs from what the code generates. When that test fails, run
    this script and commit the result.

    The script builds Wolfgang.Barefoot.Core in Release, loads the assembly (and, when asked for, the
    assemblies it depends on, from beside it or the NuGet package folder) and writes each document
    with LF line endings and no byte-order mark.

.PARAMETER NoBuild
    Use the Release build that is already there instead of building first.

.EXAMPLE
    pwsh ./scripts/Update-GeneratedDocs.ps1
#>
[CmdletBinding()]
param(
    [switch]$NoBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/Wolfgang.Barefoot.Core/Wolfgang.Barefoot.Core.csproj'
$assembly = Join-Path $root 'src/Wolfgang.Barefoot.Core/bin/Release/net10.0/Wolfgang.Barefoot.Core.dll'

if (-not $NoBuild) {
    dotnet build $project --configuration Release --nologo --verbosity quiet
    if ($LASTEXITCODE -ne 0) {
        throw "The build of $project failed."
    }
}

if (-not (Test-Path -LiteralPath $assembly)) {
    throw "$assembly does not exist. Run without -NoBuild."
}

# The assemblies Core depends on, by simple name: the projects it references sit beside it, and the
# packages are read from the NuGet package folder at the paths Core's deps.json gives.
$binDirectory = Split-Path -Parent $assembly
$packageRoot = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path ([Environment]::GetFolderPath('UserProfile')) '.nuget/packages' }
$deps = Get-Content -LiteralPath (Join-Path $binDirectory 'Wolfgang.Barefoot.Core.deps.json') -Raw | ConvertFrom-Json -AsHashtable
$dependencies = @{}
foreach ($target in $deps['targets'].Values) {
    foreach ($library in $target.GetEnumerator()) {
        if (-not $library.Value.ContainsKey('runtime')) {
            continue
        }

        $info = $deps['libraries'][$library.Key]
        foreach ($file in $library.Value['runtime'].Keys) {
            $path = if ($info['type'] -eq 'project') { Join-Path $binDirectory (Split-Path -Leaf $file) } else { Join-Path $packageRoot $info['path'] $file }
            $dependencies[[System.IO.Path]::GetFileNameWithoutExtension($file)] = $path
        }
    }
}

# Each is loaded once, so every type that refers to it sees the same copy.
$resolved = @{}
$resolve = {
    param($resolveSender, $resolveArgs)
    $name = [System.Reflection.AssemblyName]::new($resolveArgs.Name).Name
    if (-not $resolved.ContainsKey($name) -and $dependencies.ContainsKey($name) -and (Test-Path -LiteralPath $dependencies[$name])) {
        $resolved[$name] = [System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($dependencies[$name]))
    }

    return $resolved[$name]
}.GetNewClosure()
[System.AppDomain]::CurrentDomain.add_AssemblyResolve([System.ResolveEventHandler]$resolve)

# Loaded from bytes so the file is not held open and a later build can replace it.
$loaded =[System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes($assembly))
$exitCodes = $loaded.GetType('Wolfgang.Barefoot.Core.Hosting.ExitCodes', $true)
$errorCodes = $loaded.GetType('Wolfgang.Barefoot.Core.Keys.ErrorCodes', $true)

$documents = [ordered]@{
    'docs/EXIT-CODES.md' = $exitCodes.GetMethod('ToMarkdown').Invoke($null, @())
    'docs/api/errors.md' = $errorCodes.GetMethod('ToMarkdown', [type[]]@()).Invoke($null, @())
}

$utf8 = [System.Text.UTF8Encoding]::new($false)
foreach ($entry in $documents.GetEnumerator()) {
    $path = Join-Path $root $entry.Key
    [System.IO.File]::WriteAllText($path, $entry.Value, $utf8)
    Write-Host "Wrote $($entry.Key)"
}
