#Requires -Version 7.0
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0.0' }

<#
.SYNOPSIS
    Pester 5 tests for "scripts/changelog.ps1 check".

.DESCRIPTION
    Each case builds a throwaway git repository with a base commit and a PR commit, then runs the real
    script in it as a child process and reads its exit code. Covers the ordinary fragment rule and the
    two release shapes: release/X.Y.Z into develop (assembles the fragments) and develop into main
    (carries the new "## [x.y.z]" section but deletes no fragment).

    Run from the repository root:
        Invoke-Pester -Path ./scripts/changelog.Tests.ps1 -Output Detailed
#>

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

BeforeAll {
    $script:ScriptPath = Join-Path $PSScriptRoot 'changelog.ps1'

    $script:Unreleased = "# Changelog`n`n## [Unreleased]`n"
    $script:Released = "# Changelog`n`n## [Unreleased]`n`n## [0.1.0] - 2027-01-01`n`n### Added`n`n- The first feature.`n"
    $script:Fragment = "type: feature`n`nA consumer-visible change.`n"

    function Write-RepoFile
    {
        param([string]$Root, [string]$Path, [string]$Content)
        $full = Join-Path $Root $Path
        New-Item -ItemType Directory -Force -Path (Split-Path $full) | Out-Null
        Set-Content -Path $full -Value $Content -NoNewline -Encoding utf8NoBOM
    }

    function Invoke-Git
    {
        param([string]$Root, [Parameter(ValueFromRemainingArguments)][string[]]$GitArgs)
        $out = & git -C $Root @GitArgs 2>&1
        if ($LASTEXITCODE -ne 0) { throw "git $($GitArgs -join ' ') failed: $out" }
    }

    # Builds a repository whose "base" branch holds $Base and whose checked-out branch adds $Head
    # on top (a path mapped to $null is deleted), then runs "changelog.ps1 check -BaseRef base".
    function Invoke-CheckScenario
    {
        param([hashtable]$Base, [hashtable]$Head, [string]$Labels = '')

        $root = Join-Path ([System.IO.Path]::GetTempPath()) "changelog-check-$([guid]::NewGuid().ToString('N'))"
        New-Item -ItemType Directory -Path $root | Out-Null
        try
        {
            Invoke-Git $root init --quiet --initial-branch=base
            Invoke-Git $root config user.email 'test@example.invalid'
            Invoke-Git $root config user.name 'test'
            Invoke-Git $root config core.autocrlf false
            Write-RepoFile $root 'changelog/unreleased/README.md' "# Fragments`n"
            foreach ($k in $Base.Keys) { Write-RepoFile $root $k $Base[$k] }
            Invoke-Git $root add -A
            Invoke-Git $root commit --quiet -m base
            Invoke-Git $root switch --quiet -c pr
            foreach ($k in $Head.Keys)
            {
                if ($null -eq $Head[$k]) { Invoke-Git $root rm --quiet -- $k }
                else { Write-RepoFile $root $k $Head[$k] }
            }
            Invoke-Git $root add -A
            Invoke-Git $root commit --quiet -m pr

            Push-Location $root
            try
            {
                $output = & pwsh -NoProfile -File $script:ScriptPath check -BaseRef base -Labels $Labels 2>&1
                return [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
            }
            finally { Pop-Location }
        }
        finally
        {
            Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue
        }
    }
}

Describe 'changelog.ps1 check' {
    It 'A_src_change_without_a_fragment_fails' {
        $r = Invoke-CheckScenario -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}' } -Head @{ 'src/A.cs' = 'class A { int x; }' }
        $r.ExitCode | Should -Be 1 -Because $r.Output
    }

    It 'A_src_change_with_a_fragment_passes' {
        $r = Invoke-CheckScenario -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}' } -Head @{ 'src/A.cs' = 'class A { int x; }'; 'changelog/unreleased/a.md' = $Fragment }
        $r.ExitCode | Should -Be 0 -Because $r.Output
    }

    It 'A_src_change_with_the_no_changelog_label_passes' {
        $r = Invoke-CheckScenario -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}' } -Head @{ 'src/A.cs' = 'class A { int x; }' } -Labels 'no-changelog'
        $r.ExitCode | Should -Be 0 -Because $r.Output
    }

    It 'The_release_branch_into_develop_that_assembles_the_fragments_passes' {
        $r = Invoke-CheckScenario `
            -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}'; 'changelog/unreleased/a.md' = $Fragment } `
            -Head @{ 'CHANGELOG.md' = $Released; 'src/A.cs' = 'class A { /* 0.1.0 */ }'; 'changelog/unreleased/a.md' = $null }
        $r.ExitCode | Should -Be 0 -Because $r.Output
    }

    It 'Develop_into_main_with_a_new_version_heading_and_no_deleted_fragment_passes' {
        $r = Invoke-CheckScenario `
            -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}' } `
            -Head @{ 'CHANGELOG.md' = $Released; 'src/A.cs' = 'class A { /* 0.1.0 */ }' }
        $r.ExitCode | Should -Be 0 -Because $r.Output
        $r.Output | Should -Match 'new release heading\(s\) in CHANGELOG\.md : 0\.1\.0'
    }

    It 'A_src_change_that_edits_the_changelog_without_a_new_version_heading_fails' {
        $r = Invoke-CheckScenario `
            -Base @{ 'CHANGELOG.md' = $Released; 'src/A.cs' = 'class A {}' } `
            -Head @{ 'CHANGELOG.md' = ($Released + "- Another line under an existing heading.`n"); 'src/A.cs' = 'class A { int x; }' }
        $r.ExitCode | Should -Be 1 -Because $r.Output
    }

    It 'A_src_change_that_edits_the_unreleased_heading_only_fails' {
        $r = Invoke-CheckScenario `
            -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}' } `
            -Head @{ 'CHANGELOG.md' = ($Unreleased + "`n- A hand-written note.`n"); 'src/A.cs' = 'class A { int x; }' }
        $r.ExitCode | Should -Be 1 -Because $r.Output
    }

    It 'Deleting_someone_elses_fragment_and_editing_the_changelog_is_not_a_release' {
        $r = Invoke-CheckScenario `
            -Base @{ 'CHANGELOG.md' = $Unreleased; 'src/A.cs' = 'class A {}'; 'changelog/unreleased/a.md' = $Fragment; 'changelog/unreleased/b.md' = $Fragment } `
            -Head @{ 'CHANGELOG.md' = ($Unreleased + "`n- A hand-written note.`n"); 'src/A.cs' = 'class A { int x; }'; 'changelog/unreleased/a.md' = $null }
        $r.ExitCode | Should -Be 1 -Because $r.Output
    }
}
