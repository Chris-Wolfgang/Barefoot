type: internal

The run store's claim retry is internal so tests can lose the race on purpose: it tries three times in all and forgets what it read between tries.
