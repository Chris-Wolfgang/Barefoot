type: internal

`DatabaseReadiness.WaitUntilReadyAsync` and `SchemaReport.RequireUpToDate`, which nothing called, are removed, and the API no longer records connection failures it never read; it still reports a lost connection to readiness.
