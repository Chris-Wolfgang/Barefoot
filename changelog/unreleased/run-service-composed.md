type: feature

`Business` has the run lifecycle as one service (`RunService`, the implementation of `IRunService`): start, resume, claim, report, complete, abort and finish, each handed to the part that owns it. No host composes it yet.
