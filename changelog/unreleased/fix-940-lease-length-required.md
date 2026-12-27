type: fix

`RunStart.Decide` now requires the lease length. Before, a caller that left it out compiled and silently turned off the recent-claim rule, so a run between a stored result and its next claim could be closed as Incomplete under its worker.
