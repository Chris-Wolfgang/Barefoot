type: feature

`DatabaseReadiness` is the readiness state machine of ADR 0001: it probes the database only when a request asks, one probe at a time, and reports Waking, Ready, QuotaExhausted, MissingMigration, NewerSchema or Unavailable.
