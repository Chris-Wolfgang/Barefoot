type: internal

`ApiClient` sends a failed call again within the budget of ADR 0001: a `GET` or a change that names its version after a dropped connection, a timeout or a `database.waking` / `database.unavailable` answer; a create only when it never reached the API. It waits one second, doubling, at most 20 seconds, at most 8 times. `ApiClient.Create` now takes a `TimeProvider`.
