type: fix

A page cursor that was edited to carry the largest possible position no longer makes the position of the next page wrap around to a negative number. The position stops at the largest value. No cursor is refused for its position, because rows can be removed between two pages and a position past the end is then legitimate.
