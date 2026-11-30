type: internal

`Business` has the attempt-token rule for a reported result (`ResultAcceptance`, ADR 0003): the first result of the current attempt is stored, the same one again is a repeat, a different one is a conflict (`422`), and one for an earlier or expired attempt is superseded (`409`). No service uses it yet.
