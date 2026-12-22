#!/usr/bin/env pwsh
#Requires -Version 7.0

<#
.SYNOPSIS
    The semiweekly job: refresh the catalog, do the run, send the digests, each step gated on its
    exit code, and one GitHub issue per kind of failure (ADR 0007, Barefoot#81).

.DESCRIPTION
    Runs on the home machine as a Windows scheduled task (DESIGN "Semiweekly job";
    docs/SCHEDULED-JOB.md says how to register it). The steps, in order:

        bf-scraper refresh-catalog
        bf-scraper run
        bf send-digests --run <id>

    ADR 0007 names two catalog steps, refresh-airports and refresh-resorts. bf-scraper has one verb,
    refresh-catalog, that reads both lists from one load of the page (docs/BF-SCRAPER.md), so the
    job has one catalog step.

    After each step the job reads the exit code:
      - a code marked *stops* in docs/EXIT-CODES.md (5, 7, 8, 9, 10, 11) ends the job: no later
        step can work. The list is read from that file, which a test keeps equal to the ExitCode
        enum, so this script holds no copy of it;
      - any other code goes on to the next step: after a partial run (2) or a tripped breaker (3)
        the digests for what did complete are still sent.

    The job failed when a step exited with a code other than 0, 2 or 3. A failed job opens an issue
    through scripts/report-failure.ps1 (workflow key `semiweekly-job`, signature `exit-<code>`), or
    comments on the open one with that signature; a job that did not fail closes them. The job's
    own exit code is the code that made it fail; otherwise the first 2 or 3; otherwise 0. The task's
    history therefore reads the same table.

    send-digests needs the id of the run it sends (Barefoot#801, open). Until that is decided the
    step runs only when -DigestRunId is given, and otherwise is logged as not run.

    The functions can be loaded without running anything by dot-sourcing the file, as
    scripts/semiweekly-job.Tests.ps1 does.

.PARAMETER Scraper
    The bf-scraper executable. Default: `bf-scraper` from PATH.

.PARAMETER Admin
    The bf executable. Default: `bf` from PATH.

.PARAMETER DigestRunId
    The run whose digests send-digests sends. Without it the step is not run (Barefoot#801).

.PARAMETER Repository
    owner/name the failure issue is opened in. Default: Chris-Wolfgang/Barefoot.

.PARAMETER LogFolder
    Where the job's log goes. Default: the hosts' own log folder, %LOCALAPPDATA%\Barefoot\logs.

.PARAMETER IncludeOutput
    Put the failing step's last 40 lines of output in the issue. Off by default: the repository is
    public and the output can name resorts and the API's address. Without it the issue holds the
    step list, the exit codes and the path of the log on this machine.

.PARAMETER NoReport
    Run the steps and write the log, but open, comment on or close no issue.

.PARAMETER DryRun
    Passed to report-failure.ps1: it reads issues and prints what it would write, and writes nothing.

.EXAMPLE
    pwsh -NoProfile -File C:\Source\GitHub\barefoot\scripts\semiweekly-job.ps1 `
        -Scraper C:\Barefoot\bf-scraper\bf-scraper.exe -Admin C:\Barefoot\bf\bf.exe

    The scheduled task's action.
#>
[CmdletBinding()]
param
(
    [string]$Scraper = 'bf-scraper',

    [string]$Admin = 'bf',

    [string]$DigestRunId = '',

    [string]$Repository = 'Chris-Wolfgang/Barefoot',

    [string]$LogFolder = '',

    [switch]$IncludeOutput,

    [switch]$NoReport,

    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The codes after which the job continues and is not a failure: Ok, Partial, BreakerTripped (ADR 0007).
$script:NotAFailure = @(0, 2, 3)



function Get-JobStopCode
{
    <#
    .SYNOPSIS
        The exit codes the job stops on: the rows of docs/EXIT-CODES.md whose last column is "stops".
    #>
    [CmdletBinding()]
    [OutputType([int[]])]
    param
    (
        [Parameter(Mandatory)]
        [string]$Path
    )

    $codes = foreach ($line in Get-Content -LiteralPath $Path)
    {
        if ($line -match '^\|\s*(\d+)\s*\|.*\|\s*stops\s*\|\s*$')
        {
            [int]$Matches[1]
        }
    }

    $codes = @($codes)
    if ($codes.Count -eq 0)
    {
        throw "No exit code marked 'stops' in $Path. The table's format changed: fix Get-JobStopCode."
    }

    return $codes
}



function Get-JobStep
{
    <#
    .SYNOPSIS
        The job's steps, in order. A step whose NotRun is set is logged and skipped.
    #>
    [CmdletBinding()]
    [OutputType([pscustomobject[]])]
    param
    (
        [Parameter(Mandatory)]
        [string]$Scraper,

        [Parameter(Mandatory)]
        [string]$Admin,

        [AllowEmptyString()]
        [string]$DigestRunId = ''
    )

    $digests = if ($DigestRunId)
    {
        [pscustomobject]@{ Name = 'send-digests'; Executable = $Admin; Arguments = @('send-digests', '--run', $DigestRunId); NotRun = '' }
    }
    else
    {
        [pscustomobject]@{ Name = 'send-digests'; Executable = $Admin; Arguments = @('send-digests'); NotRun = 'no run id: how the job learns it is Barefoot#801' }
    }

    return @(
        [pscustomobject]@{ Name = 'refresh-catalog'; Executable = $Scraper; Arguments = @('refresh-catalog'); NotRun = '' }
        [pscustomobject]@{ Name = 'run'; Executable = $Scraper; Arguments = @('run'); NotRun = '' }
        $digests
    )
}



function Test-JobFailure
{
    <#
    .SYNOPSIS
        Whether a step's exit code makes the job a failure: anything but 0, 2 or 3.
    #>
    [CmdletBinding()]
    [OutputType([bool])]
    param
    (
        [Parameter(Mandatory)]
        [int]$Code
    )

    return $script:NotAFailure -notcontains $Code
}



function Get-JobResult
{
    <#
    .SYNOPSIS
        The job's outcome from the steps that ran: whether it failed, its exit code, and the
        signature and title of its issue.
    .PARAMETER Steps
        Objects with Name and Code, in the order they ran.
    #>
    [CmdletBinding()]
    [OutputType([pscustomobject])]
    param
    (
        [AllowEmptyCollection()]
        [object[]]$Steps = @(),

        [Parameter(Mandatory)]
        [int[]]$StopCodes
    )

    $failing = @($Steps | Where-Object { Test-JobFailure -Code $_.Code }) | Select-Object -First 1
    if ($null -ne $failing)
    {
        $verb = if ($StopCodes -contains $failing.Code) { 'stopped the job' } else { 'failed' }

        return [pscustomobject]@{
            Failed    = $true
            ExitCode  = [int]$failing.Code
            Signature = "exit-$($failing.Code)"
            Title     = "$($failing.Name) $verb with exit code $($failing.Code)"
        }
    }

    $warning = @($Steps | Where-Object { $_.Code -ne 0 }) | Select-Object -First 1
    return [pscustomobject]@{
        Failed    = $false
        ExitCode  = if ($null -ne $warning) { [int]$warning.Code } else { 0 }
        Signature = ''
        Title     = ''
    }
}



function Format-JobSummary
{
    <#
    .SYNOPSIS
        One line per step: what ran and the code it exited with, or why it did not run.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param
    (
        [AllowEmptyCollection()]
        [object[]]$Steps = @()
    )

    $lines = foreach ($step in $Steps)
    {
        if ($null -eq $step.Code)
        {
            "- $($step.Name): not run ($($step.NotRun))"
        }
        else
        {
            "- $($step.Name): exit code $($step.Code)"
        }
    }

    return ($lines -join "`n")
}



function Invoke-JobStep
{
    <#
    .SYNOPSIS
        Runs one step, appends what it writes (both streams) to the log, and returns its exit code
        and its output lines. A step that cannot be started is exit code 1.
    #>
    [CmdletBinding()]
    [OutputType([pscustomobject])]
    param
    (
        [Parameter(Mandatory)]
        [pscustomobject]$Step,

        [Parameter(Mandatory)]
        [string]$LogPath
    )

    Add-Content -LiteralPath $LogPath -Value "> $($Step.Executable) $($Step.Arguments -join ' ')"
    try
    {
        $output = @(& $Step.Executable @($Step.Arguments) 2>&1 | ForEach-Object { "$_" })
        $code = $LASTEXITCODE
    }
    catch
    {
        $output = @("could not start $($Step.Executable): $($_.Exception.Message)")
        $code = 1
    }

    if ($output.Count -gt 0)
    {
        Add-Content -LiteralPath $LogPath -Value $output
    }
    Add-Content -LiteralPath $LogPath -Value "< exit code $code"

    return [pscustomobject]@{ Code = [int]$code; Output = $output }
}



function Invoke-Job
{
    <#
    .SYNOPSIS
        Runs the steps in order and stops after one whose code is in StopCodes.
    .OUTPUTS
        One object per step: Name, NotRun, Code (null when not run) and Output.
    #>
    [CmdletBinding()]
    [OutputType([pscustomobject[]])]
    param
    (
        [Parameter(Mandatory)]
        [object[]]$Steps,

        [Parameter(Mandatory)]
        [int[]]$StopCodes,

        [Parameter(Mandatory)]
        [string]$LogPath
    )

    $stopped = $false
    foreach ($step in $Steps)
    {
        if ($stopped)
        {
            [pscustomobject]@{ Name = $step.Name; NotRun = 'an earlier step stopped the job'; Code = $null; Output = @() }
            continue
        }
        if ($step.NotRun)
        {
            Add-Content -LiteralPath $LogPath -Value "- $($step.Name) not run: $($step.NotRun)"
            [pscustomobject]@{ Name = $step.Name; NotRun = $step.NotRun; Code = $null; Output = @() }
            continue
        }

        $ran = Invoke-JobStep -Step $step -LogPath $LogPath
        [pscustomobject]@{ Name = $step.Name; NotRun = ''; Code = $ran.Code; Output = $ran.Output }
        $stopped = $StopCodes -contains $ran.Code
    }
}



function Format-JobIssueBody
{
    <#
    .SYNOPSIS
        What the failure issue says: the steps, where the log is, and, only when asked, the failing
        step's last 40 lines.
    #>
    [CmdletBinding()]
    [OutputType([string])]
    param
    (
        [AllowEmptyCollection()]
        [object[]]$Steps = @(),

        [Parameter(Mandatory)]
        [string]$LogPath,

        [switch]$IncludeOutput
    )

    $text = "Steps:`n$(Format-JobSummary -Steps $Steps)`n`nThe full log is on the machine that ran the job: $LogPath"
    if ($IncludeOutput)
    {
        $failing = @($Steps | Where-Object { $null -ne $_.Code -and (Test-JobFailure -Code $_.Code) }) | Select-Object -First 1
        if ($null -ne $failing)
        {
            $text += "`n`nLast lines of $($failing.Name):`n" + ((@($failing.Output) | Select-Object -Last 40) -join "`n")
        }
    }

    return $text
}



# ---------------------------------------------------------------------------------------------
# Entry point. Skipped when the file is dot-sourced, so tests can load the functions alone.
# ---------------------------------------------------------------------------------------------

if ($MyInvocation.InvocationName -eq '.')
{
    return
}

$root = Split-Path -Parent $PSScriptRoot
$stopCodes = Get-JobStopCode -Path (Join-Path $root 'docs/EXIT-CODES.md')

if (-not $LogFolder)
{
    $LogFolder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Barefoot/logs'
}
New-Item -ItemType Directory -Force -Path $LogFolder | Out-Null
$stamp = [DateTime]::Now.ToString('yyyyMMdd-HHmmss', [Globalization.CultureInfo]::InvariantCulture)
$logPath = Join-Path $LogFolder "semiweekly-job-$stamp.log"

$steps = Get-JobStep -Scraper $Scraper -Admin $Admin -DigestRunId $DigestRunId
$ran = @(Invoke-Job -Steps $steps -StopCodes $stopCodes -LogPath $logPath)
$result = Get-JobResult -Steps @($ran | Where-Object { $null -ne $_.Code }) -StopCodes $stopCodes

Add-Content -LiteralPath $logPath -Value "job exit code $($result.ExitCode)"
Write-Output (Format-JobSummary -Steps $ran)

if (-not $NoReport)
{
    $report = Join-Path $PSScriptRoot 'report-failure.ps1'
    try
    {
        if ($result.Failed)
        {
            $bodyPath = Join-Path $LogFolder "semiweekly-job-$stamp.issue.txt"
            Set-Content -LiteralPath $bodyPath -Value (Format-JobIssueBody -Steps $ran -LogPath $logPath -IncludeOutput:$IncludeOutput)
            & $report -Repository $Repository -Workflow 'semiweekly-job' -Outcome failed -Signature $result.Signature `
                -Title $result.Title -BodyPath $bodyPath `
                -SuggestedFix 'docs/EXIT-CODES.md says what the code means; docs/SCHEDULED-JOB.md says what to do about it.' `
                -DryRun:$DryRun
        }
        else
        {
            & $report -Repository $Repository -Workflow 'semiweekly-job' -Outcome succeeded -DryRun:$DryRun
        }
    }
    catch
    {
        # The job's own exit code still goes to the task's history.
        Add-Content -LiteralPath $logPath -Value "the issue could not be written: $($_.Exception.Message)"
        Write-Warning "The issue could not be written: $($_.Exception.Message)"
    }
}

exit $result.ExitCode
