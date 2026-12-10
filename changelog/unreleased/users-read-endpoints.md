type: feature

`GET /api/v0/users` lists the people who have signed in, one page at a time (`find`, `canOwnSearchOnly`, `after`, `before`, `sort`, `size`), and `GET /api/v0/users/{id}` reads one of them; both need `users.manage`. `GET /api/v0/users/me` reads the caller's own row and needs `own.read`. A single row carries its `ETag`, and `If-None-Match` with it is answered `304`.
