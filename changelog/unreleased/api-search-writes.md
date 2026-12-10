type: feature

`POST /api/v0/searches` creates a search for the caller as a Draft and answers `201` with its `Location` and `ETag`; `PUT /api/v0/searches/{id}` replaces its definition at the version `If-Match` names. Both need `searches.edit_own`. A definition that breaks a rule of the search validator is answered `422` with the rule's code, and a request body the API cannot read is answered `400 request.malformed` as a problem detail.
