type: internal

`Core` reads a whole request for a page of a list (`PageQuery`, ADR 0012 §5): size, sort and cursor together. Both cursors at once, a cursor sent the wrong way round, and a cursor issued under another sort are refused as malformed. No list uses it yet.
