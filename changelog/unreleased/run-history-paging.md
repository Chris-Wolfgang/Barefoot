type: internal

The store reads the runs that are over a page at a time, latest first, by an index on run (started_utc, id), with their work and digests counted.
