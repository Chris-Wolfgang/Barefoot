type: internal

`ApiClient.Runs` implements `IRunService` over HTTP, the worker's side of a run: start, resume (none when nothing is unfinished), claim a lookup or a flight set (none when no work is left), report each result, complete a search, abort and finish. None names a version, so none is repeated unless it never reached the API. The run monitor is now `ApiClient.RunMonitor`.
