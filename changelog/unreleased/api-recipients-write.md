type: feature

An Admin reads any user's address book with `GET /api/v0/users/{userId}/recipients` and adds to it with `POST /api/v0/users/{userId}/recipients` (ADR 0006 §2). A duplicate address is `409 recipient.address_taken`; the owner's own address and a full book are `422`; an unknown user is `404 user.not_found`.
