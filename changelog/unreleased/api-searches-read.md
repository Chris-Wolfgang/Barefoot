type: feature

`GET /api/v0/searches` lists, a page at a time, the searches the caller sees: their own, or every owner's for an Admin, narrowed by status, by text or to one owner (`ownerId`). `GET /api/v0/searches/{id}` answers one search with its version as a strong ETag, `304` when `If-None-Match` names it, and `404 search.not_found` when it does not exist or is not the caller's. Both need the `own.read` permission.
