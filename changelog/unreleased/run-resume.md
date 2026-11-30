type: internal

The last run can be resumed (`RunStarter.ResumeAsync` in `Business`, `RunStore.ReopenAsync` in `Data`, ADR 0019): a run that did not succeed is put back in progress, the work that failed waits again, every lease is given back and the time already worked is added up. A last run that succeeded, or no run at all, answers "nothing to resume". No endpoint calls it yet.
