type: internal

`Core` reads the sort a caller asks a list for (`PageSort`, ADR 0012 §5): one field name, a leading `-` for descending, the list's own order when none is named, and a refusal for a field the list cannot be ordered by. No list uses it yet.
