type: internal

`ApiExitCodes.Of` gives the exit code a headless tool ends with when an API call failed: `VersionMismatch` for a contract mismatch, `ApiUnavailable` when the API could not be reached or timed out, and `QuotaExhausted`, `MissingMigration`, `Refused` or `DatabaseUnavailable` for a readiness `503`, as docs/MIGRATE.md lists them.
