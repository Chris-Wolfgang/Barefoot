type: internal

A worker can claim a flight set (`RunClaims.ClaimFlightSetAsync`, `RunStore.ClaimFlightSetAsync`), under the same rules as a room lookup: one that waits and that nobody holds, leased for `run.lease_seconds` with a new attempt token. The answer names a resort the flight set serves, because the site shows flights only after a room is chosen. No endpoint calls it yet.
