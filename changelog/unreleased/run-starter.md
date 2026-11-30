type: internal

`Business` starts a run (`RunStarter.StartAsync`): it refuses with `409 run.in_progress` only while a worker holds a lease on the run before it, closes a run that was left in progress, plans what the new run covers and has the store create it. The first three run settings are registered as typed keys (`run.min_lead_days`, `run.politeness_delay_ms`, `run.politeness_jitter_ms`). No endpoint calls it yet.
