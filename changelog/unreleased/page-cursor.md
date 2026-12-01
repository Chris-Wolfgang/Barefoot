type: internal

`Core` has the cursor of a paged list (`PageCursor`, ADR 0012 §5): the row a page continues from, the sort it was issued under, and the position and total counted when the list was first asked for, written as one opaque text that is safe in a query string. Text that is not a cursor is refused. No list uses it yet.
