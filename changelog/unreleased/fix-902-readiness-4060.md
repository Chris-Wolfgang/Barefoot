type: fix

The API readiness probe now reports a database that is resuming or cannot be opened as unavailable, waiting for it within the retry budget, instead of reading it as one with no migrations applied.
