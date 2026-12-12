type: internal

`ApiClient.Recipients` implements `IRecipientService` over HTTP on one user's address book (list, create, update, delete), and adds `ListOwnAsync` for the caller's own book. Each call is signed in, and a change sends its version as `If-Match`.
