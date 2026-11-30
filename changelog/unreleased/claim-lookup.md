type: internal

A worker can claim a room lookup (`RunClaims.ClaimLookupAsync` in `Business`, `RunStore.ClaimLookupAsync` in `Data`): the waiting lookup with the highest run order that nobody holds is leased for `run.lease_seconds` with a new attempt token. A run that does not exist answers `404 run.not_found`, a finished one `409 run.not_in_progress`. No endpoint calls it yet.
