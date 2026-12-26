type: docs

The documentation of `DatabaseReadiness.Elapsed` and of `ElapsedSeconds` on `GET /readiness` no longer says it counts how long a probe "has taken so far": it is how long the last probe that ended took, and it is zero while a probe is in flight.
