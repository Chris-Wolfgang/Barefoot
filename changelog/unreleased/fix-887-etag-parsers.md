type: fix

`GET /settings/{key}` now answers `304` when `If-None-Match` names the current version as a weak tag, in a list, or as `*`, as `/searches/{id}` and `/users/*` already did, and compares tags as exact strings, so `"01"` no longer counts as version 1.
