# bf-scraper

This document is the operator contract for `bf-scraper` (`Wolfgang.Barefoot.Scraper`): the verbs `version`,
`refresh-catalog` and `run`. It describes what the code does today. It restates ADR 0003 (the run's work
list), ADR 0007 (the three hosts and the shared `ExitCode` enum), ADR 0010 §8 (the contract check), ADR 0011
(the politeness values come with the run) and ADR 0017 §6 (a refused snapshot). It adds no decision, except
that the catalog is one verb, `refresh-catalog`, where ADR 0007 names two (`refresh-airports`,
`refresh-resorts`): both lists come from one load of the same page.

## What it is

- `bf-scraper` is the worker on the home machine: the only process with a browser (DESIGN §2).
- It drives the public booking site in Chromium through Playwright, one lookup at a time, and posts what it
  read to the API. It never opens a database connection.
- The run loop owns the politeness: the pause between lookups, two retries of a failed lookup, and the
  breaker that stops the run after ten lookups in a row fail on the site. The pause comes with the run.

## Set up once per machine

1. Build or publish `bf-scraper`. The folder holds `playwright.ps1` beside `bf-scraper.exe`.
2. Install the Chromium its Playwright version drives: `pwsh <that folder>/playwright.ps1 install chromium`.
3. Set the API's address: `Api:BaseUrl` (the environment variable `Api__BaseUrl`, or user secrets). Until
   Entra is connected it sends no token, so the API must run with `Auth:Mode` `Local` (docs/SETTINGS.md).

## Verbs

| Verb | What it does |
|---|---|
| `version` | Prints this build's version and contract revision. Calls nothing. |
| `refresh-catalog [--headed]` | Reads the airport and resort lists from one load of the site's Vacation page, posts the airports, then the resorts, and prints one line per snapshot: added, updated, deactivated and left untouched. |
| `run [--resume] [--headed]` | Starts a run (or, with `--resume`, goes on with the last unfinished one), claims each room lookup and then each flight set, does it on the site and reports it; then completes the searches and finishes the run. The first Ctrl+C stops after the lookup in hand; the second stops at once. |

Every verb but `version` first checks the API's contract revision (exit 5 when it differs). Chromium runs
headless unless the verb is given `--headed`; a first run is best watched, since one step was once seen
to fail headless (docs/API-NOTES.md). Chromium opens only after the API has answered, and closes when the
verb ends.

## Exit codes

From the shared table ([EXIT-CODES.md](EXIT-CODES.md)):

- `refresh-catalog`: 0 both snapshots applied; 2 the API left some entries untouched (each is logged as a
  warning); 10 the API refused a snapshot (422), and nothing after it was posted, so the scheduled job
  stops; 1 Chromium failed or the page did not read, before anything was posted.
- `run`: 0 the run finished Complete; 2 it finished Incomplete, was stopped with Ctrl+C, or was ended
  elsewhere; 3 the breaker tripped and the run was aborted, resume later; 1 the run finished Failed, or
  Chromium would not start and no run was started.
- Either: 4 bad arguments or `Api:BaseUrl` not set or not valid; 5, 7, 8, 9 and 11 as the API answered.

When Chromium will not start, the verb says so in one line that ends with the install command above.

The scheduled job runs `refresh-catalog`, then `run`, and acts on these codes as
[SCHEDULED-JOB.md](SCHEDULED-JOB.md) says.
