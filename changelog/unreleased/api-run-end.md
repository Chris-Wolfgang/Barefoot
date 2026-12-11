type: feature

Add `POST /runs/{id}/finish` and `POST /runs/{id}/abort`. A worker with the execute-runs permission ends a run: finish answers the run with the status its work earned (Complete, Incomplete or Failed), and abort stores the worker's reason and answers `204`, leaving what is left for a resume.
