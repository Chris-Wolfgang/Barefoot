type: fix

`LastRun` and `RunState` now require `LastClaimUtc`. Before, a caller that left it out compiled and got `null`, which silently skipped the recent-claim check (ADR 0020), so a run between a stored result and its next claim could be closed under its worker.
