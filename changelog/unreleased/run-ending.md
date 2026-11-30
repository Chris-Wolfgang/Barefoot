type: internal

A run can be ended (`RunEnding.FinishAsync` and `AbortAsync` in `Business`, `RunStore.ReadWorkAsync` and `CloseAsync` in `Data`): the run and each search in it end as Complete, Incomplete or Failed, derived from where the work stands; an abort also stores its reason; every lease still held is given back. A run that is already finished answers `409 run.not_in_progress`. No endpoint calls it yet.
