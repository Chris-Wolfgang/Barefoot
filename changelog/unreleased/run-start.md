type: internal

`Business` has the rules for starting and resuming a run (`RunStart`, ADR 0019): a new run starts unless a worker holds a live lease on the run before it, a run left in progress is closed first, and only a last run that did not succeed can be resumed. No service uses it yet.
