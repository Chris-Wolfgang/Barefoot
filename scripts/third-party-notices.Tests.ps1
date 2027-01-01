#Requires -Version 7.0
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0.0' }

<#
.SYNOPSIS
    Pester 5 tests for the distribution rule in scripts/third-party-notices.ps1.

.DESCRIPTION
    Covers Get-DistributedPackages: which packages of a project.assets.json are distributed and
    which are build-time only. The fixture is a small assets file written inline; nothing is
    restored and no tool runs.

    Run from the repository root:
        Invoke-Pester -Path ./scripts/third-party-notices.Tests.ps1 -Output Detailed
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

BeforeAll {
    # Dot-sourcing loads the functions and skips the script's entry point.
    . (Join-Path $PSScriptRoot 'third-party-notices.ps1')

    # App references Shipped.Lib and Shared.Lib normally and Design.Tool with PrivateAssets="all".
    # Design.Tool brings in Design.Only (only through it) and Shared.Lib (also reachable normally).
    # Shipped.Lib brings in Some.Analyzers (an analyzers/ folder and nothing else) and
    # Lib.WithAnalyzers (an analyzers/ folder and a runtime assembly). Sdk.Assets is private but
    # referenced by the SDK itself (autoReferenced). The project reference brings in Project.Dep.
    $script:FixtureJson = @'
{
  "version": 3,
  "targets": {
    "net10.0": {
      "Shipped.Lib/1.0.0": {
        "type": "package",
        "dependencies": { "Some.Analyzers": "2.0.0", "Lib.WithAnalyzers": "3.0.0" },
        "compile": { "lib/net10.0/Shipped.Lib.dll": {} },
        "runtime": { "lib/net10.0/Shipped.Lib.dll": {} }
      },
      "Shared.Lib/1.0.0": {
        "type": "package",
        "compile": { "lib/net10.0/_._": {} },
        "runtime": { "lib/net10.0/Shared.Lib.dll": {} }
      },
      "Design.Tool/1.0.0": {
        "type": "package",
        "dependencies": { "Design.Only": "1.0.0", "Shared.Lib": "1.0.0" },
        "compile": { "lib/net10.0/_._": {} },
        "runtime": { "lib/net10.0/Design.Tool.dll": {} }
      },
      "Design.Only/1.0.0": {
        "type": "package",
        "runtime": { "lib/net10.0/Design.Only.dll": {} }
      },
      "Some.Analyzers/2.0.0": {
        "type": "package",
        "build": { "buildTransitive/Some.Analyzers.props": {} }
      },
      "Lib.WithAnalyzers/3.0.0": {
        "type": "package",
        "runtime": { "lib/net10.0/Lib.WithAnalyzers.dll": {} }
      },
      "Sdk.Assets/1.0.0": {
        "type": "package",
        "build": { "build/Sdk.Assets.props": {} }
      },
      "Project.Dep/1.0.0": {
        "type": "package",
        "runtime": { "lib/net10.0/Project.Dep.dll": {} }
      },
      "Other.Project/0.0.0": {
        "type": "project",
        "dependencies": { "Project.Dep": "1.0.0" },
        "runtime": { "bin/placeholder/Other.Project.dll": {} }
      }
    }
  },
  "libraries": {
    "Shipped.Lib/1.0.0": { "type": "package", "files": [ "lib/net10.0/Shipped.Lib.dll" ] },
    "Shared.Lib/1.0.0": { "type": "package", "files": [ "lib/net10.0/Shared.Lib.dll" ] },
    "Design.Tool/1.0.0": { "type": "package", "files": [ "lib/net10.0/Design.Tool.dll" ] },
    "Design.Only/1.0.0": { "type": "package", "files": [ "lib/net10.0/Design.Only.dll" ] },
    "Some.Analyzers/2.0.0": { "type": "package", "files": [ "analyzers/dotnet/cs/Some.Analyzers.dll", "buildTransitive/Some.Analyzers.props" ] },
    "Lib.WithAnalyzers/3.0.0": { "type": "package", "files": [ "analyzers/dotnet/cs/Lib.Gen.dll", "lib/net10.0/Lib.WithAnalyzers.dll" ] },
    "Sdk.Assets/1.0.0": { "type": "package", "files": [ "_framework/app.js", "build/Sdk.Assets.props" ] },
    "Project.Dep/1.0.0": { "type": "package", "files": [ "lib/net10.0/Project.Dep.dll" ] },
    "Other.Project/0.0.0": { "type": "project", "path": "../Other.Project/Other.Project.csproj" }
  },
  "project": {
    "frameworks": {
      "net10.0": {
        "targetAlias": "net10.0",
        "dependencies": {
          "Shipped.Lib": { "target": "Package", "version": "[1.0.0, )" },
          "Shared.Lib": { "target": "Package", "version": "[1.0.0, )" },
          "Design.Tool": { "target": "Package", "version": "[1.0.0, )", "suppressParent": "All" },
          "Sdk.Assets": { "target": "Package", "version": "[1.0.0, )", "suppressParent": "All", "autoReferenced": true }
        }
      }
    }
  }
}
'@

    function Get-FixtureResult
    {
        param
        (
            [System.Collections.IDictionary]$Assets = ($script:FixtureJson | ConvertFrom-Json -AsHashtable)
        )

        return Get-DistributedPackages $Assets
    }
}



Describe 'Get-DistributedPackages' {

    It 'leaves out a package reachable only through a PrivateAssets="all" reference' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Design.Only/1.0.0') | Should -BeFalse
        $result.Excluded.Contains('Design.Only/1.0.0') | Should -BeTrue
    }

    It 'leaves out the PrivateAssets="all" reference itself' {
        $result = Get-FixtureResult
        $result.Excluded.Contains('Design.Tool/1.0.0') | Should -BeTrue
    }

    It 'lists a package reachable both through a private and a distributed reference' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Shared.Lib/1.0.0') | Should -BeTrue
    }

    It 'leaves out an analyzer-only package even when a distributed package depends on it' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Some.Analyzers/2.0.0') | Should -BeFalse
        $result.Excluded.Contains('Some.Analyzers/2.0.0') | Should -BeTrue
    }

    It 'lists a package that has analyzers and a runtime assembly' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Lib.WithAnalyzers/3.0.0') | Should -BeTrue
    }

    It 'lists a private package the SDK references implicitly' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Sdk.Assets/1.0.0') | Should -BeTrue
    }

    It 'lists the packages a referenced project brings in, and not the project itself' {
        $result = Get-FixtureResult
        $result.Shipped.Contains('Project.Dep/1.0.0') | Should -BeTrue
        $result.Shipped.Contains('Other.Project/0.0.0') | Should -BeFalse
        $result.Excluded.Contains('Other.Project/0.0.0') | Should -BeFalse
    }

    It 'matches package ids without regard to case' {
        $result = Get-FixtureResult
        $result.Excluded.Contains('design.only/1.0.0') | Should -BeTrue
    }

    It 'uses the framework references for a runtime-specific target' {
        $assets = $script:FixtureJson | ConvertFrom-Json -AsHashtable
        $assets['targets']['net10.0/win-x64'] = $assets['targets']['net10.0']
        $assets['targets'].Remove('net10.0')
        $result = Get-FixtureResult -Assets $assets
        $result.Shipped.Contains('Shipped.Lib/1.0.0') | Should -BeTrue
        $result.Excluded.Contains('Design.Only/1.0.0') | Should -BeTrue
    }
}
