type: feature

Add `POST /runs/{id}/requests/claim` and `POST /runs/{id}/flight-sets/claim`: a worker with the execute-runs permission leases the next room lookup or flight set of a run, with an attempt token and the lease expiry the API sets from `run.lease_seconds`; `204` when none is left.
