type: internal

The range check of `digest.max_recipients_per_owner` is written with `IsInRange`, as the coding conventions ask of a check with two bounds. Nothing changes for a caller.
