type: internal

`ApiClient.Searches` implements `ISearchService` over HTTP: list with filter and page, get, create (your own or for a user), update, activate, deactivate and delete. Every call is signed in, and each change sends its version as `If-Match`. No host uses the client yet.
