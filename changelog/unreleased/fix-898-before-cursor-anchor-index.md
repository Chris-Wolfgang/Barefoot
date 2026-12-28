type: fix

A list page opened with a `before` cursor now reports the right position (`firstItemIndex`) when the caller asks for a different page size than the page that gave the cursor. Before, the position was worked out from the old page's size, so going back with a larger or smaller `size` showed rows numbered wrongly. The cursor text keeps its format, but a `before` cursor now carries the position of the row it goes back from; a `before` cursor issued before this change is read with the new meaning, so the first page it opens may report a position up to one page size off.
