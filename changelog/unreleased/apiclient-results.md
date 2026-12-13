type: feature

`ResultClient`, exposed as `ApiClient.Results`, implements `IResultService` over HTTP: `listSearchRuns`, `getResultSummary` and `listResults` (the scope sent as its number). `ListFlightOptionsAsync` fails with `NotSupportedException` until the API has `listFlightOptions`.
