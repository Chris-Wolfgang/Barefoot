type: docs

The OpenAPI summary of `POST /runs/resume` now says it answers `409` while a worker holds a lease or claimed work within one lease length, as `POST /runs` already did.
