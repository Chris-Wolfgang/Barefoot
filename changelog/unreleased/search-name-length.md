type: fix

A search name longer than 200 characters, the length that is stored, is refused when the search is validated, with the new error code `search.name_too_long`. Before, it was reported valid and would have failed when stored.
