type: internal

A new project, `Wolfgang.Barefoot.ApiClient`, starts the hand-written API client of ADR 0010. It has `ApiClient.Create(HttpClient, ITokenProvider)`, the `GET /version` client, the contract-revision check with its two sentences, and the `[Operation]` binding. A test checks every binding against the committed OpenAPI document. No host uses the client yet.
