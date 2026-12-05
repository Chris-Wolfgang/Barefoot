type: internal

The test kit's `InMemoryRunStore` keeps runs, their work and the attempts of their lookups and flight sets by id: it answers nothing for an id it does not hold, refuses to claim from, end or reopen a run it does not know, refuses an ending that misses a search of the run, and a claim sets the attempt a later read reports.
