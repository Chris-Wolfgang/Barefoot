type: internal

New project `Wolfgang.Barefoot.Api.Tests.Contract` (ADR 0010 §5, slice 8 of the API foundation plan). It runs the real API host in memory over an empty SQLite database and drives the real `ApiClient` through every search operation: create, get, list (page and filter), update, activate, deactivate and delete. It also covers the 401, 404, 412 and 503 mappings.
