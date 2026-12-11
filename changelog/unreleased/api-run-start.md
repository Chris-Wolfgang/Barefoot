type: feature

Add `POST /runs` and `POST /runs/resume`. A worker with the execute-runs permission starts a run over every active search, with its whole work list and the politeness values to use (`201`), or resumes the last unfinished run (`200`; `404` `run.nothing_to_resume` when there is none). Either is `409` while a worker holds a lease.
