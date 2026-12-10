type: feature

`GET /api/v0/runs` lists the runs that are over a page at a time, latest first, and `GET /api/v0/runs/current` answers the run in flight (or `204` when there is none), each for callers who may read runs.
