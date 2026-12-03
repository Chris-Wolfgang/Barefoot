type: internal

`Core` has the five error codes a data endpoint answers with while the database is not ready (`DatabaseErrors`): `database.waking`, `database.quota_exhausted`, `database.missing_migration`, `database.newer_schema` and `database.unavailable`, each a `503`, as `docs/API-CONVENTIONS.md` lists them. No endpoint uses them yet.
