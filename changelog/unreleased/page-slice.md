type: internal

`Core` makes a page of a list from the rows fetched for it (`PageSlice`, ADR 0012 §5): the rows, the cursors of the neighbouring pages, the position of the first row and the total, which is counted once and then carried in the cursors. No list uses it yet.
