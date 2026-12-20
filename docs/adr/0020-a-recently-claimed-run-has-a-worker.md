# ADR 0020 — A run claimed within one lease length still has a worker

- **Status:** Accepted, 2026-12-19. Amends [ADR 0019](0019-a-run-is-resumed-only-when-asked.md) §6
  (when a worker counts as working on the run)
- **Deciders:** the owner (Barefoot#424)
- **Scope:** `Business` (`RunStart`, `RunStarter`), `Data` (the last run as starting and resuming read
  it), `POST /runs`, `POST /runs/resume`

## Context

ADR 0019 §6 lets `POST /runs` close a run that was left in progress, and answers `409` only "while
the earlier run holds a lease that has not expired, which means a worker is working on it at this
moment". A resume follows the same test before it puts failed work back in the queue.

A live lease is not the only sign of a worker. Storing a result gives the lease back, so a run holds
no lease between a stored result and the worker's next claim, and none while the worker completes
its searches and ends the run. A `POST /runs` in one of those gaps closed the live run as
`Incomplete` and started another under the worker; a resume re-queued the run's failed work while
the worker was still on it (Barefoot#424).

## Decision

**A run also counts as having a worker while its last claim (`Run.LastClaimUtc`) is less than one
lease length (`run.lease_seconds`) ago.** Every claim of a room lookup or a flight set sets
`LastClaimUtc` to the instant of the claim.

So, for a run that is `InProgress`:

- `POST /runs` answers `409 run.in_progress` while a lease on the run is live **or** the run was
  claimed within one lease length, and only then. Otherwise it closes the run and starts a new one,
  as ADR 0019 §6 says.
- `POST /runs/resume` is refused the same way, and puts nothing back in the queue.

The window is the lease length because a claim's lease ends exactly one lease length after the
claim: a worker that keeps working claims again well within it, and a worker that died is taken as
gone no later than a lease it had taken would have run out. The window ends at the same instant a
lease taken by that claim would: at `LastClaimUtc + run.lease_seconds` the run no longer counts as
busy.

## Not chosen

- *A separate setting for the window.* One more knob with no use of its own: the lease length is
  already the time after which a silent worker is taken as gone.
- *Keeping the lease until the next claim.* It would change what a lease means to every other rule
  (result acceptance, the monitor) to close one gap in this one.
- *A heartbeat endpoint.* New API surface and a new duty for the worker, for what the last claim
  already tells.

## Consequences

- After a worker crashes, a new run or a resume waits up to one lease length after its last claim,
  where before it could go ahead as soon as the leases had run out. The `409` says to try again
  when the worker has finished.
- A worker that takes longer than one lease length between two claims (or between its last claim
  and ending the run) is still taken as gone, as before.
- A claim that finds nothing left ("none left") is not a claim and does not move `LastClaimUtc`.
- `DESIGN.md` §"Runs" and the `run.in_progress` row of `API-CONVENTIONS.md` name the wider rule.
