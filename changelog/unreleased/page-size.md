type: internal

`Core` has the rule for the size of a page of a list (`PageSize`, ADR 0012 §5): 25 when the caller names none, never more than 200, and less than one row is a malformed request. No list uses it yet.
