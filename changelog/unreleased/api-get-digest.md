type: feature

`GET /api/v0/digests/{id}` answers the stored subject and bodies of one digest, exactly as it was or will be mailed. A user reads the digests of their own searches and an Admin anyone's; a digest the caller may not see is `404 digest.not_found`.
