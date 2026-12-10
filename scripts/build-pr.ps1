#!/usr/bin/env pwsh
<#
.SYNOPSIS
    Runs most of the Windows section of pr.yaml locally. Necessary before pushing,
    but not sufficient - see .DESCRIPTION for what only CI runs.

.DESCRIPTION
    Replicates the PR workflow's Windows stage locally so you can verify
    your changes will pass before pushing. Runs in order:
      1. Restore and build (Release)
      2. Run all tests across all target frameworks
      3. Generate coverage report and enforce threshold
      4. Run DevSkim security scan
      5. Run gitleaks secrets scan

    It deliberately does NOT cover everything pr.yaml does. InspectCode, the
    changelog-fragment check, the solution-consistency check and the coverage-row
    ledger are CI-only, so a clean run here does not guarantee a green PR.

.PARAMETER SkipTests
    Skip test execution (build only).

.PARAMETER SkipCoverage
    Skip coverage report generation and threshold enforcement.

.PARAMETER SkipSecurity
    Skip DevSkim and gitleaks scans.

.PARAMETER CoverageThreshold
    Minimum line coverage for PRODUCTION assemblies (anything under src/).
    Defaults to 95. Mirrors CODECOV_MINIMUM in pr.yaml.

.PARAMETER TestCoverageThreshold
    Minimum line coverage for TEST assemblies (anything under tests/).
    Defaults to 100 — test code that never executes has no purpose. Mirrors
    CODECOV_TEST_MINIMUM in pr.yaml.

.EXAMPLE
    pwsh ./scripts/build-pr.ps1
    pwsh ./scripts/build-pr.ps1 -SkipSecurity
    pwsh ./scripts/build-pr.ps1 -CoverageThreshold 80
#>
param(
    [switch]$SkipTests,
    [switch]$SkipCoverage,
    [switch]$SkipSecurity,
    [int]$CoverageThreshold = 95,
    [int]$TestCoverageThreshold = 100
)

$ErrorActionPreference = 'Stop'
$failed = @()

function Write-Step($message) {
    Write-Host ""
    Write-Host "==========================================" -ForegroundColor Cyan
    Write-Host $message -ForegroundColor Cyan
    Write-Host "==========================================" -ForegroundColor Cyan
}

function Write-Pass($message) {
    Write-Host $message -ForegroundColor Green
}

function Write-Fail($message) {
    Write-Host $message -ForegroundColor Red
}


# Restores the tools pinned in .config/dotnet-tools.json once per run. Local tools
# resolve through the repo's manifest, so nothing needs ~/.dotnet/tools on PATH.
$script:localToolsRestored = $false
function Restore-LocalTools {
    if ($script:localToolsRestored) { return $true }
    dotnet tool restore | Out-Host
    if ($LASTEXITCODE -ne 0) {
        Write-Fail "dotnet tool restore failed (see .config/dotnet-tools.json)"
        return $false
    }
    $script:localToolsRestored = $true
    return $true
}

# ============================================================================
# STEP 1: Restore and Build
# ============================================================================
Write-Step "Step 1: Restore and Build (Release)"

dotnet restore
if ($LASTEXITCODE -ne 0) {
    Write-Fail "Restore failed"
    $failed += "Restore"
}
else {
    dotnet build --no-restore --configuration Release
    if ($LASTEXITCODE -ne 0) {
        Write-Fail "Build failed"
        $failed += "Build"
    }
    else {
        Write-Pass "Build succeeded"
    }
}

# ============================================================================
# STEP 2: Run Tests
# ============================================================================
if (-not $SkipTests -and $failed.Count -eq 0) {
    Write-Step "Step 2: Run Tests (all target frameworks)"

    # Results from an earlier run would be merged into this run's coverage report and could
    # hide or invent misses; start every run from a clean slate.
    foreach ($stale in @('TestResults', 'CoverageReport')) {
        if (Test-Path $stale) { Remove-Item $stale -Recurse -Force }
    }

    # Mirrors pr.yaml's Stage 2 TFM parity check (guard 3). Findings are
    # warnings (exit 0); a non-zero exit means the evaluation itself broke and
    # is a failure here exactly as it is in CI.
    if (Test-Path './scripts/tfm-parity.ps1') {
        & pwsh -NoProfile -File './scripts/tfm-parity.ps1'
        if ($LASTEXITCODE -ne 0) {
            Write-Fail "TFM parity guard failed to run (exit $LASTEXITCODE)"
            $failed += "TFM parity"
        }
    }

    $testProjects = @(Get-ChildItem -Path './tests' -Recurse -File -Include '*.csproj', '*.vbproj', '*.fsproj' -ErrorAction SilentlyContinue)

    if ($testProjects.Count -eq 0) {
        # If ./src has projects, fail — silent skip would diverge from CI's
        # strict gate. If neither ./src nor ./tests has projects (template-pack
        # / in-dev repos), the skip is legitimate.
        $srcHasProjects = @(Get-ChildItem -Path './src' -Recurse -File -Include '*.csproj','*.vbproj','*.fsproj' -ErrorAction SilentlyContinue).Count -gt 0
        if ($srcHasProjects) {
            Write-Fail "./tests has no test projects but ./src contains projects — refusing to silently skip the coverage gate."
            $failed += "Tests"
        }
        else {
            Write-Host "No test projects found in ./tests and no ./src projects — skipping (template-pack / in-dev shape)."
        }
    }
    else {
        foreach ($testProj in $testProjects) {
            Write-Host ""
            Write-Host "Testing: $($testProj.FullName)" -ForegroundColor White

            # Evaluate the TFMs through MSBuild exactly as pr.yaml does, so
            # values inherited from Directory.Build.props or set conditionally
            # are seen; a regex over the raw csproj misses both.
            # A failed evaluation (broken csproj, missing SDK) is a failure, as it is in
            # pr.yaml. It printed nothing, so without the exit-code check it read as
            # "no target frameworks" and the project was skipped.
            $tfmRaw = (dotnet msbuild $testProj.FullName -noLogo -p:Configuration=Release -getProperty:TargetFrameworks 2>$null |
                Where-Object { $_ -and "$_".Trim() } | Select-Object -Last 1)
            $tfmEvalExit = $LASTEXITCODE
            if ($tfmEvalExit -eq 0 -and -not $tfmRaw) {
                $tfmRaw = (dotnet msbuild $testProj.FullName -noLogo -p:Configuration=Release -getProperty:TargetFramework 2>$null |
                    Where-Object { $_ -and "$_".Trim() } | Select-Object -Last 1)
                $tfmEvalExit = $LASTEXITCODE
            }
            if ($tfmEvalExit -ne 0) {
                Write-Fail "  MSBuild could not evaluate the target frameworks of $($testProj.Name) (exit $tfmEvalExit). Run: dotnet msbuild `"$($testProj.FullName)`" -getProperty:TargetFrameworks"
                $failed += "Tests (TFM evaluation: $($testProj.Name))"
                break
            }
            $tfmRaw = ("$tfmRaw" -replace '^TargetFrameworks?[=:]\s*', '') -replace '\s', ''

            if (-not $tfmRaw) {
                Write-Host "  No target frameworks found — skipping" -ForegroundColor Yellow
                continue
            }

            $frameworks = @($tfmRaw -split ';' |
                Where-Object { $_ -match '^net(5\.0|6\.0|7\.0|8\.0|9\.0|10\.0|462|47|471|472|48|481|coreapp3\.1)$' })

            if ($frameworks.Count -eq 0) {
                Write-Host "  No compatible frameworks — skipping" -ForegroundColor Yellow
                continue
            }

            # Only projects that really run tests: an AOT smoke executable or a
            # fixture under tests/ has nothing for the test adapter to execute and
            # would trip the zero-tests guard below. IsTestProject comes from
            # Microsoft.NET.Test.Sdk's props, imported per TFM after restore, so
            # check it per framework and fall back to the PackageReference itself
            # (mirrors scripts/tfm-parity.ps1).
            $isTestProject = $false
            foreach ($fw in $frameworks) {
                $isTest = (dotnet msbuild $testProj.FullName -noLogo -p:Configuration=Release "-p:TargetFramework=$fw" -getProperty:IsTestProject 2>$null |
                    Where-Object { $_ -and "$_".Trim() } | Select-Object -Last 1)
                if (("$isTest" -replace '^IsTestProject[=:]\s*', '').Trim() -ieq 'true') { $isTestProject = $true; break }
                $refs = (dotnet msbuild $testProj.FullName -noLogo -p:Configuration=Release "-p:TargetFramework=$fw" -getItem:PackageReference 2>$null | Out-String)
                if ($refs.Trim() -and ((ConvertFrom-Json $refs).Items.PackageReference | Where-Object { $_.Identity -ieq 'Microsoft.NET.Test.Sdk' })) { $isTestProject = $true; break }
            }
            if (-not $isTestProject) {
                Write-Host "  Not a test project (no IsTestProject / Microsoft.NET.Test.Sdk) — skipping dotnet test" -ForegroundColor Yellow
                continue
            }

            Write-Host "  Frameworks: $($frameworks -join ', ')"

            foreach ($fw in $frameworks) {
                Write-Host "  Testing: $fw" -ForegroundColor Yellow

                $testArgs = @(
                    $testProj.FullName,
                    '--configuration', 'Release',
                    '--framework', $fw,
                    '--logger', 'console;verbosity=normal'
                )

                if ($fw -match '^net([5-9]|[1-9][0-9]+)\.') {
                    $testArgs += '--collect:XPlat Code Coverage'
                    $testArgs += '--results-directory'
                    $testArgs += './TestResults'
                    if (Test-Path 'coverlet.runsettings') {
                        $testArgs += '--settings'
                        $testArgs += 'coverlet.runsettings'
                    }
                }

                # Mirrors pr.yaml's zero-tests-ran guard: `dotnet test` exits 0
                # when the runner finds NO tests, so check the summary too.
                $testLog = [System.IO.Path]::GetTempFileName()
                dotnet test @testArgs 2>&1 | Tee-Object -FilePath $testLog

                if ($LASTEXITCODE -ne 0) {
                    Write-Fail "  Tests failed for $fw"
                    $failed += "Tests ($fw)"
                    break
                }
                $testOutput = Get-Content $testLog -Raw
                Remove-Item $testLog -Force -ErrorAction SilentlyContinue
                # verbosity=normal prints "Total tests: N"; minimal (pr.yaml) prints "Total: N" — accept both.
                if ($testOutput -match 'No test is available' -or $testOutput -notmatch '(?i)total(?: tests)?:\s*[1-9][0-9]*') {
                    Write-Fail "  Zero tests ran for $fw — the test adapter found nothing to execute (missing/incompatible xunit.runner.visualstudio for this TFM?)"
                    $failed += "Tests (${fw}: zero ran)"
                    break
                }
            }

            if ($failed.Count -gt 0) { break }
        }

        if ($failed.Count -eq 0) {
            Write-Pass "All tests passed"
        }
    }
}

# ============================================================================
# STEP 3: Coverage Report and Threshold
# ============================================================================
if (-not $SkipTests -and -not $SkipCoverage -and $failed.Count -eq 0) {
    Write-Step "Step 3: Coverage Report (src ${CoverageThreshold}%, tests ${TestCoverageThreshold}%)"

    $coverageFiles = Get-ChildItem -Path TestResults -Recurse -Filter coverage.cobertura.xml -ErrorAction SilentlyContinue

    if (-not $coverageFiles) {
        # pr.yaml fails here rather than skipping: no coverage files means the collector
        # produced nothing, so the gate cannot run - and a gate that cannot run must fail,
        # or a local "all checks passed" hides a broken collector.
        Write-Fail "No coverage files found - the collector produced nothing, so the coverage gate cannot run"
        $failed += "Coverage"
    }
    else {
        # ReportGenerator is pinned in .config/dotnet-tools.json, exactly as pr.yaml
        # uses it. Run it as a local tool: no global install, no PATH dependency, so
        # it works from any shell or account that has `dotnet` on PATH.
        if (-not (Restore-LocalTools)) {
            $failed += "Coverage"
        }

        dotnet reportgenerator `
            -reports:"TestResults/**/coverage.cobertura.xml" `
            -targetdir:"CoverageReport" `
            -reporttypes:"Html;TextSummary;MarkdownSummaryGithub;CsvSummary"

        if (Test-Path "CoverageReport/Summary.txt") {
            Write-Host ""
            Get-Content "CoverageReport/Summary.txt"
            Write-Host ""

            # Assembly names produced by projects under tests/ — mirrors pr.yaml.
            # Identify test assemblies by LOCATION, never by name: shipped product
            # packages such as Wolfgang.Etl.TestKit contain "Test" and live in src/.
            $testAssemblies = @()
            if (Test-Path "tests") {
                Get-ChildItem -Path "tests" -Recurse -File -Include *.csproj,*.vbproj,*.fsproj | ForEach-Object {
                    $m = [regex]::Match((Get-Content $_.FullName -Raw), '<AssemblyName>([^<]+)</AssemblyName>')
                    $testAssemblies += $(if ($m.Success) { $m.Groups[1].Value.Trim() } else { $_.BaseName })
                }
            }

            $failedProjects = @()
            $matched = 0
            foreach ($line in (Get-Content "CoverageReport/Summary.txt")) {
                # Anchor on `^(\S+)` — NOT `^\s*(\S+)`. The leading `\s*` used to
                # let ReportGenerator's indented per-class rows match, so individual
                # classes were gated as if they were projects (the same defect
                # pr.yaml's Stage 1 had via a bare `read -r`). Only assembly rows
                # are gated; an assembly only reaches 100% when every class does.
                if ($line -match '^(\S+)\s+(\d+(?:\.\d+)?)%\s*$' -and $line -notmatch '^Summary') {
                    $module = $Matches[1]
                    $percent = [int][math]::Floor([double]$Matches[2])
                    $matched++

                    $isTest    = $testAssemblies -contains $module
                    $applies   = if ($isTest) { $TestCoverageThreshold } else { $CoverageThreshold }

                    if ($percent -lt $applies) {
                        Write-Fail "  $module — ${percent}% (below ${applies}%)"
                        $failedProjects += "$module (${percent}%, needs ${applies}%)"
                    }
                    else {
                        Write-Pass "  $module — ${percent}%"
                    }
                }
            }

            # Every project under src/ must have a row. The loop above gates only the rows
            # that exist: a src/ assembly that no test project loads is not in the report at
            # all, so "every src/ assembly meets the threshold" would pass with that one at 0 %.
            # Same assembly-name rule as for the test projects.
            $coverageRows = @(Get-Content "CoverageReport/Summary.txt" | Where-Object { $_ -match '^\S' } | ForEach-Object { ($_ -split '\s+')[0] })
            if (Test-Path "src") {
                Get-ChildItem -Path "src" -Recurse -File -Include *.csproj,*.vbproj,*.fsproj | ForEach-Object {
                    $m = [regex]::Match((Get-Content $_.FullName -Raw), '<AssemblyName>([^<]+)</AssemblyName>')
                    $srcAssembly = if ($m.Success) { $m.Groups[1].Value.Trim() } else { $_.BaseName }
                    if ($coverageRows -notcontains $srcAssembly) {
                        Write-Host "Checking src module: '$srcAssembly' - Coverage: none collected"
                        Write-Host "  ❌ FAIL: no row in the coverage report - no test project loads this assembly" -ForegroundColor Red
                        $failedProjects += "$srcAssembly (no coverage data, needs ${CoverageThreshold}%)"
                    }
                }
            }

            if ($matched -eq 0) {
                # Mirror pr.yaml: a parser/format drift that matches zero modules
                # must fail loudly, not silently pass the gate.
                Write-Fail "Coverage parser matched 0 modules in Summary.txt — regex or report format is out of sync. Refusing to silently pass the gate."
                $failed += "Coverage"
            }
            elseif ($failedProjects.Count -gt 0) {
                Write-Fail "Coverage gate FAILED: $($failedProjects -join ', ')"
                $failed += "Coverage"
            }
            else {
                Write-Pass "Coverage gate passed"
            }
        }
        else {
            # Diverged from pr.yaml behavior in the past — that would let a local
            # "All checks passed" silently hide ReportGenerator failures while CI
            # rejected the same situation. Fail loudly here too, so local matches CI.
            Write-Fail "Coverage report not generated (CoverageReport/Summary.txt missing) — ReportGenerator likely failed."
            $failed += "Coverage"
        }
    }
}

# ============================================================================
# STEP 4: DevSkim Security Scan
# ============================================================================
if (-not $SkipSecurity) {
    Write-Step "Step 4: DevSkim Security Scan"

    # Pinned in .config/dotnet-tools.json and run as a local tool, as pr.yaml does.
    # A global `devskim` lookup used to fail silently when ~/.dotnet/tools was not on
    # PATH: analyze never ran, no results file was written, and the step reported
    # "No security issues found". Any failure to run is now a failure.
    # Same arguments as pr.yaml's "Run DevSkim security scan" step, which says why each
    # glob is there: SARIF output, and every result fails whatever its severity.
    $devskimRan = $false
    $devskimExit = $null
    $devskimSarif = 'devskim-results.sarif'
    Remove-Item $devskimSarif -ErrorAction SilentlyContinue
    if (Restore-LocalTools) {
        dotnet devskim analyze `
            --source-code . `
            --file-format sarif `
            --output-file $devskimSarif `
            --ignore-rule-ids DS176209 `
            --ignore-globs "**/api/**,**/CoverageReport/**,**/TestResults/**,**/.github/license-audit/url-license-mappings.json,**/scripts/check-migration.sh,**/tests/Wolfgang.Barefoot.Api.Tests.Unit/ContractDocumentTests.cs,**/tests/Wolfgang.Barefoot.Api.Tests.Unit/Data/ApiDatabaseTests.cs,**/tests/Wolfgang.Barefoot.Business.Tests.Unit/Runs/ResultAcceptanceTests.cs,**/tests/Wolfgang.Barefoot.Business.Tests.Unit/Runs/ResultBodyTests.cs,**/tests/Wolfgang.Barefoot.Core.Tests.Unit/Entities/ResultEntitiesTests.cs,**/tests/Wolfgang.Barefoot.Core.Tests.Unit/Entities/RunEntitiesTests.cs,**/tests/Wolfgang.Barefoot.Data.Tests.Unit/Runs/RunStoreClaimFlightSetTests.cs,**/tests/Wolfgang.Barefoot.Data.Tests.Unit/Runs/RunStoreClaimTests.cs,**/tests/Wolfgang.Barefoot.Data.Tests.Unit/Runs/RunStoreFlightsTests.cs,**/tests/Wolfgang.Barefoot.Data.Tests.Unit/Runs/RunStoreRoomsTests.cs,**/tests/Wolfgang.Barefoot.Maintenance.Tests.Unit/SqlServerDatabaseTests.cs"
        # Mirror pr.yaml, where a non-zero exit fails the DevSkim step.
        $devskimExit = $LASTEXITCODE
        $devskimRan = ($devskimExit -eq 0)
    }

    if (-not $devskimRan) {
        Write-Fail "DevSkim did not complete successfully (exit code $devskimExit)"
        $failed += "DevSkim"
    }
    elseif (-not (Test-Path $devskimSarif) -or (Get-Item $devskimSarif).Length -eq 0) {
        # No results file means nothing was checked; a clean scan still writes one.
        Write-Fail "DevSkim wrote no $devskimSarif - the scan did not complete, so nothing was checked"
        $failed += "DevSkim"
    }
    else {
        $sarif = $null
        try { $sarif = Get-Content $devskimSarif -Raw | ConvertFrom-Json } catch { $sarif = $null }
        $runs = @(if ($sarif) { $sarif.runs })
        if ($runs.Count -eq 0 -or @($runs | Where-Object { $null -eq $_ -or $_.PSObject.Properties.Name -notcontains 'results' -or $null -eq $_.results }).Count -gt 0) {
            Write-Fail "$devskimSarif is not a SARIF file with a results array - refusing to read it as clean"
            $failed += "DevSkim"
        }
        else {
            $findings = @($runs | ForEach-Object { $_.results } | Where-Object { $_ })
            if ($findings.Count -gt 0) {
                foreach ($finding in $findings) {
                    $where = $finding.locations[0].physicalLocation
                    Write-Host ("  {0}:{1} [{2}] {3} {4}" -f $where.artifactLocation.uri, $where.region.startLine, $finding.properties.DevSkimSeverity, $finding.ruleId, $finding.message.text)
                }
                Write-Fail "DevSkim reported $($findings.Count) finding(s). Every finding fails, whatever its severity."
                $failed += "DevSkim"
            }
            else {
                Write-Pass "DevSkim reported no findings"
            }
        }
    }
    Remove-Item $devskimSarif -ErrorAction SilentlyContinue
}

# ============================================================================
# STEP 5: Gitleaks Secrets Scan
# ============================================================================
if (-not $SkipSecurity) {
    Write-Step "Step 5: Gitleaks Secrets Scan"

    $gitleaksReady = $true
    $gitleaks = Get-Command gitleaks -ErrorAction SilentlyContinue
    if (-not $gitleaks) {
        Write-Host "gitleaks not found — installing..."
        # Keep in step with GITLEAKS_VERSION in .github/workflows/pr.yaml.
        $version = "8.30.1"
        # SHA-256 of every archive this script can pick, from gitleaks_<version>_checksums.txt
        # on the release page. pr.yaml verifies its download the same way: a binary that
        # is about to read the whole repository history is not run unverified. When
        # bumping $version, replace all five (the linux_x64 one is pr.yaml's GITLEAKS_SHA256).
        $checksums = @{
            "gitleaks_${version}_windows_x64.zip"    = 'd29144deff3a68aa93ced33dddf84b7fdc26070add4aa0f4513094c8332afc4e' # DevSkim: ignore DS173237 - a published checksum, not a key
            "gitleaks_${version}_linux_x64.tar.gz"   = '551f6fc83ea457d62a0d98237cbad105af8d557003051f41f3e7ca7b3f2470eb' # DevSkim: ignore DS173237 - a published checksum, not a key
            "gitleaks_${version}_linux_arm64.tar.gz" = 'e4a487ee7ccd7d3a7f7ec08657610aa3606637dab924210b3aee62570fb4b080' # DevSkim: ignore DS173237 - a published checksum, not a key
            "gitleaks_${version}_darwin_x64.tar.gz"  = 'dfe101a4db2255fc85120ac7f3d25e4342c3c20cf749f2c20a18081af1952709' # DevSkim: ignore DS173237 - a published checksum, not a key
            "gitleaks_${version}_darwin_arm64.tar.gz" = 'b40ab0ae55c505963e365f271a8d3846efbc170aa17f2607f13df610a9aeb6a5' # DevSkim: ignore DS173237 - a published checksum, not a key
        }
        $onWindows = [bool]($IsWindows -or $env:OS -match 'Windows')
        if ($onWindows) {
            $archive = "gitleaks_${version}_windows_x64.zip"
            $dest = Join-Path $env:LOCALAPPDATA "gitleaks"
        }
        else {
            # gitleaks ships separate darwin / linux builds, and on both we
            # also have to pick between x64 and arm64 (Apple Silicon on macOS,
            # ARM64 dev boards / cloud VMs on Linux). Without this branch the
            # POSIX path would download the wrong-OS tarball or install an
            # incompatible binary. Comparing to the strongly-typed enum value
            # (rather than the string "Arm64") avoids implicit-conversion
            # surprises across PowerShell hosts.
            $arm64 = [System.Runtime.InteropServices.Architecture]::Arm64
            $arch = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq $arm64) { 'arm64' } else { 'x64' }
            if ($IsMacOS) {
                $archive = "gitleaks_${version}_darwin_${arch}.tar.gz"
            }
            else {
                $archive = "gitleaks_${version}_linux_${arch}.tar.gz"
            }
            # Install to a user-writable location instead of /usr/local/bin
            # (which would require sudo for most local dev shells). $HOME/.local/bin
            # is on PATH by default on most Linux distros and macOS; if not, prepend it.
            $dest = Join-Path $HOME ".local/bin"
        }
        $url = "https://github.com/gitleaks/gitleaks/releases/download/v${version}/$archive"
        New-Item -ItemType Directory -Force -Path $dest | Out-Null

        # Download to a file first, on every platform: the archive is hashed before
        # anything is unpacked from it, so nothing is piped straight into tar.
        $download = Join-Path ([System.IO.Path]::GetTempPath()) $archive
        # -UseBasicParsing: required on Windows PowerShell 5.1, where the
        # default parser uses the IE engine and throws on stock/minimal
        # Windows installs. PowerShell 7+ accepts it as a no-op.
        Invoke-WebRequest -Uri $url -OutFile $download -UseBasicParsing

        $expectedHash = $checksums[$archive]
        $actualHash = (Get-FileHash -Path $download -Algorithm SHA256).Hash.ToLowerInvariant()
        if (-not $expectedHash -or $actualHash -ne $expectedHash) {
            Remove-Item $download -ErrorAction SilentlyContinue
            Write-Fail "gitleaks download $archive failed SHA-256 verification (expected '$expectedHash', got '$actualHash') - not unpacked, not run"
            $failed += "Gitleaks"
            $gitleaksReady = $false
        }
        else {
            Write-Host "gitleaks $version checksum verified"
            if ($onWindows) {
                Expand-Archive -Path $download -DestinationPath $dest -Force
            }
            else {
                # -f names the archive: GNU tar without '-f' defaults to /dev/tape (or
                # another default depending on the TAPE env var), which can hang silently.
                tar -xz -f $download -C $dest gitleaks
                if ($LASTEXITCODE -ne 0) {
                    Write-Fail "could not unpack $archive (tar exit $LASTEXITCODE)"
                    $failed += "Gitleaks"
                    $gitleaksReady = $false
                }
            }
            Remove-Item $download -ErrorAction SilentlyContinue
            if (-not ($env:PATH -split [IO.Path]::PathSeparator | Where-Object { $_ -eq $dest })) {
                $env:PATH = "$dest$([IO.Path]::PathSeparator)$env:PATH"
            }
        }
    }

    if ($gitleaksReady) {
        # `gitleaks git` (8.19+) replaces the deprecated `detect --source`.
        gitleaks git --verbose --redact .
        if ($LASTEXITCODE -ne 0) {
            Write-Fail "Gitleaks found secrets"
            $failed += "Gitleaks"
        }
        else {
            Write-Pass "No secrets detected"
        }
    }
}

# ============================================================================
# Summary
# ============================================================================
Write-Host ""
Write-Host "==========================================" -ForegroundColor Cyan
Write-Host "SUMMARY" -ForegroundColor Cyan
Write-Host "==========================================" -ForegroundColor Cyan

if ($failed.Count -gt 0) {
    Write-Fail "FAILED: $($failed -join ', ')"
    exit 1
}
else {
    Write-Pass "All checks passed"
    exit 0
}
