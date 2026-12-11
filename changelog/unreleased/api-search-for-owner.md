type: feature

Add `POST /users/{userId}/searches`. An Admin creates a search owned by another user, such as a Viewer, as a Draft. The owner must have signed in and accepted the terms in force; the search counts against the owner's limit and its digest goes to the owner.
