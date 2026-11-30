type: internal

`Business` has the service that acts on what a run could not run in full (`RunNotices`): it raises an open issue for a search whose one-time window has passed and makes that search inactive, and raises one issue per owner and resort for a resort that is offline. The test kit has an in-memory issue store. Starting a run does not call it yet.
