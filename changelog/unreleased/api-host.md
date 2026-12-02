type: feature

The API host exists (`Wolfgang.Barefoot.Api`), with one endpoint: `GET /api/v0/version` answers the build that is running, the contract version and the contract revision, to a caller with no token and without reading the database. Its tests run the real host in memory (`Wolfgang.Barefoot.Api.Tests.Integration`). It serves no data yet.
