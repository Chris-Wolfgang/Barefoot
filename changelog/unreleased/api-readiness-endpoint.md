type: feature

`GET /api/v0/readiness` answers, without sign-in, where the API stands with its database and starts a probe when one is due. The API logs each change of readiness, a failure at Warning with its SQL error numbers, and reads the free-quota error numbers and message pattern from the `Database` options.
