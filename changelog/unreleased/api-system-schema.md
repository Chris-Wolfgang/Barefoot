type: feature

`GET /api/v0/system/schema` reports, for whoever manages the settings, the migration the database is at, the one this build expects and whether they match. It answers while the database is behind or ahead of the build, from the schema the readiness probe last read, and answers `503` with the readiness code while no probe has reached the database; `503 database.quota_exhausted` carries a `Retry-After` of the instant the allowance resets.
