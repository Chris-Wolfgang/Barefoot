type: internal

`Core` has the port of the run store (`IRunStore`) and `Data` implements its read side (`RunStore`): every active search as a run takes it, with each resort's gateway and whether it is online, and the run that was started last with the latest lease it holds. No service uses it yet.
