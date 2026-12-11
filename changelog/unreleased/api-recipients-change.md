type: feature

Add `PUT` and `DELETE /users/{userId}/recipients/{id}`. An Admin changes a recipient's address and name, or removes the recipient, at the version `If-Match` names. A change answers the recipient with its new ETag and every search that names it follows; a removal answers `204` and takes the recipient off every search.
