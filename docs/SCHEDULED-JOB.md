# The scheduled job

The semiweekly job is a Windows scheduled task on the home machine (DESIGN "Semiweekly job", ADR 0007). It
runs `scripts/semiweekly-job.ps1`, which runs the steps in order, reads each step's exit code, and opens a
GitHub issue when the job fails. This page says what the job does and how to set it up. It restates ADR 0007,
ADR 0017 §6, ADR 0018 and ADR 0019 §8 and adds no decision of its own except those listed under
[Choices this page records](#choices-this-page-records).

## The steps

| Step | Command | Exit codes it uses |
|---|---|---|
| 1 | `bf-scraper refresh-catalog` | [BF-SCRAPER.md](BF-SCRAPER.md#exit-codes) |
| 2 | `bf-scraper run` (never `--resume`, ADR 0019 §8) | [BF-SCRAPER.md](BF-SCRAPER.md#exit-codes) |
| 3 | `bf send-digests --run <id>` | [BF.md](BF.md) |

ADR 0007 names two catalog steps, `refresh-airports` and `refresh-resorts`. `bf-scraper` has one verb,
`refresh-catalog`, that reads both lists from one load of the page and posts the airports, then the resorts,
so the job has one catalog step.

**Step 3 does not run yet.** `send-digests` needs the id of the run that step 2 finished, and how the job
learns it is open (Barefoot#801). Until then the job logs the step as not run, and the task's action can give
the id by hand with `-DigestRunId` when a person wants the digests of one run sent.

## What the job does with an exit code

The codes are the shared table in [EXIT-CODES.md](EXIT-CODES.md). The job reads the *stops* column of that
file, which a test keeps equal to the `ExitCode` enum, so the script holds no copy of the list.

- **Stops** on 5, 7, 8, 9, 10 or 11: no later step can work. The steps after it are logged as not run.
- **Continues** on any other code. After a partial catalog or run (2) or a tripped breaker (3) the digests
  for what did complete are still sent.
- **Fails** when a step exits with anything but 0, 2 or 3. That includes 1 and 4, which do not stop the job.
  A code outside the table (a crash) is a failure that continues, as 1 does.

The job's own exit code is the code that made it fail; otherwise the first 2 or 3; otherwise 0. Task
Scheduler's *Last Run Result* shows it in hexadecimal: `0x7` is 7, `0xA` is 10, `0xB` is 11.

## The failure issue

A failed job calls `scripts/report-failure.ps1` with the workflow key `semiweekly-job` and the signature
`exit-<code>` (docs/DELIVERY-PROCESS.md). There is one open issue per code: a second failure with the same
code comments on it instead of opening another. A job that does not fail closes every open `semiweekly-job`
issue.

The repository is public, so the issue holds the step list, the exit codes and the path of the log on the home
machine, not the steps' output. `-IncludeOutput` adds the last 40 lines of the failing step. When the issue
cannot be written (no network, `gh` not signed in) the job says so in its log and still exits with its code.

The log is `%LOCALAPPDATA%\Barefoot\logs\semiweekly-job-<yyyyMMdd-HHmmss>.log`, beside the tools' own logs.
It holds each command, everything the step wrote on both streams, and its exit code.

## Set up once per machine

1. Set up `bf-scraper` ([BF-SCRAPER.md](BF-SCRAPER.md#set-up-once-per-machine)) and `bf` ([BF.md](BF.md)),
   both with `Api:BaseUrl`, as the Windows user the task will run as: the user secrets and the Chromium
   install belong to that user.
2. Install PowerShell 7 and the GitHub CLI, and run `gh auth login` as that user with a token that may write
   issues in the repository.
3. Keep a clone of the repository on the machine. The task runs the script from it, and the script reads
   `docs/EXIT-CODES.md` and calls `scripts/report-failure.ps1` from the same clone. Pull it when the tools are
   updated, so the table matches the tools.
4. Run the job once by hand and read its log:

   ```powershell
   pwsh -NoProfile -File C:\path\to\barefoot\scripts\semiweekly-job.ps1 `
       -Scraper C:\path\to\bf-scraper.exe -Admin C:\path\to\bf.exe -NoReport
   ```

5. Register the task, as the same user:

   ```powershell
   $action = New-ScheduledTaskAction -Execute 'pwsh.exe' -Argument (
       '-NoProfile -File C:\path\to\barefoot\scripts\semiweekly-job.ps1 ' +
       '-Scraper C:\path\to\bf-scraper.exe -Admin C:\path\to\bf.exe')
   $trigger = New-ScheduledTaskTrigger -Weekly -DaysOfWeek Monday, Thursday -At 6am
   $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -ExecutionTimeLimit (New-TimeSpan -Hours 6)
   Register-ScheduledTask -TaskName 'Barefoot semiweekly job' -Action $action -Trigger $trigger -Settings $settings
   ```

   Registered this way the task runs only while the user is signed in. Task Scheduler asks for the user's
   password when the task is set to run whether the user is signed in or not; enter it there yourself.

## Choices this page records

No ADR settles these; they were made when the job was built (Barefoot#81) and are the owner's to confirm:

- the job runs as a PowerShell script on the home machine, not as a GitHub Actions workflow (the scraper needs
  the home machine's browser and address, ADR 0007);
- a failure is any code but 0, 2 and 3, so 1 and 4 open an issue although the job goes on;
- one issue per exit code, whatever step exited with it;
- the issue does not carry the steps' output unless `-IncludeOutput` is given;
- until Barefoot#801 is decided, `send-digests` runs only with `-DigestRunId`;
- the days and hour of the trigger above are an example: Monday and Thursday at 06:00.
