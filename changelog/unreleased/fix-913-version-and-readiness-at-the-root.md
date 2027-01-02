type: breaking

`GET /version` and `GET /readiness` are now at the API's root, outside `/api/v0` (ADR 0017 §10), and `ApiClient` calls them there; the `/api/v0/version` and `/api/v0/readiness` copies still answer but leave the OpenAPI document and go with `v0`, and the contract revision is raised to 3, so a client built before this is told to update.
