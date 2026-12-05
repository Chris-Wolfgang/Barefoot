type: fix

A worker that loses the race for a lookup or a flight lookup is given the next one that waits, up to three tries, and no longer the database's concurrency error. Two adds of the same recipient address at the same moment answer the second as taken (409), not with a database error.
