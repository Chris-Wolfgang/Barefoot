type: feature

Every data endpoint of the API now maps behind a readiness gate. Until the database is ready, it answers `503` with the code of the readiness state and its handler does not run; `/version`, `/readiness`, `/system/schema` and the OpenAPI document stay ungated. A connection the API cannot open sends a ready host back to probing on the next request.
