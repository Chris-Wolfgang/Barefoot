type: feature

A signed-in person records their sign-in (`POST /api/v0/users/me/sign-in`), accepts the terms (`POST /api/v0/users/me/terms`) and changes their profile (`PUT /api/v0/users/me/profile`, with `If-Match`); each needs `own.read`. An Admin signs a person out everywhere (`POST /api/v0/users/{id}/sign-out-everywhere`, with `If-Match`; `users.manage`). Local sign-in now carries the name "Unassigned".
