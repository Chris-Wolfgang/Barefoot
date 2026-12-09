type: feature

The API signs requests in by `Auth:Mode`: `None` answers a guarded endpoint with `401`, and `Local` (Development only) signs every request in as the Unassigned Admin. `401` and `403` are problem details, and an invalid mode stops the API at start-up.
