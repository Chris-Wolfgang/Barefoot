type: feature

The API connects to the database named by `ConnectionStrings:Barefoot`, with the `Database` options, an encrypted connection and the audit trail on behalf of the caller, and refuses to start when they are missing or wrong. One composition root registers the search, user and setting stores and services.
