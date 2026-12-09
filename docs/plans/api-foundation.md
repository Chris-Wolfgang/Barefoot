# API foundation — plan

Goal: the first real endpoints (searches), end to end, so that the stories blocked on "no API" can be
finished: #60, #61, #64, #70, #129, #131, #133, #134, #135, #136, #137 (part), #126 (part).

Most of the design is already decided. This plan only adds the order of work and four open choices.

## What is already decided (no new ADR needed)

| Topic | Where |
|---|---|
| One API owns the database; Core interfaces are the API surface, in `Contracts` records | ADR 0002 |
| Entra JWTs validated by the API; app roles; `RequirePermission` or `AllowAnonymous`; never redirect; 401/403 problem details; `oid` is the key; audit `user_id` = app, `on_behalf_of` = person | ADR 0005 |
| Hand-written `ApiClient` per Core interface; `[Operation]` binding; coverage test; contract tests on `WebApplicationFactory` + SQLite; revision check | ADR 0010 |
| Problem details, `If-Match` / `ETag` = `Version` (428/412), repeat-safety, keyset paging | ADR 0012, API-CONVENTIONS |
| Readiness states and `503` codes; re-probe only on a request | ADR 0001, API-CONVENTIONS "Readiness" |
| Permissions table, roles on `ICaller`, `Visibility.Of`, `SearchService`, `UnassignedCaller` | stack 581 + #583 |

## What does not exist yet

- An authentication scheme, a caller read from the request, `RequirePermission`.
- Any dependency-injection wiring: the API registers no `DbContext`, store or service.
- `DatabaseReadiness` (the state machine); only `ConnectionFailureRecorder` and `FreeQuotaClassifier` exist.
- Any data endpoint, the `ApiClient` project, the contract-test project.

## Slices (one PR each, stacked on #584)

1. **The caller from the request.** `RequestCaller : ICaller` reads `oid` and the role claims from
   `HttpContext.User`. `401 auth.not_signed_in` and `403 auth.forbidden` as problem details, no redirect.
   The pre-Entra sign-in of **choice A** below.
2. **`RequirePermission(Permission)`.** One authorization policy per permission, from `RolePermissions`.
   `EndpointAccess` tightened from "any authorization" to "a permission policy". Finishes #61.
3. **Data in the API.** `ConnectionStrings:Barefoot`, `AddDbContext` (SQL Server), the audit trail with
   `CallerAuditUserProvider` (#64), and one composition root (`AddBarefoot`) registering the stores and
   services. Missing or invalid configuration stops startup with the key named (#137, API part).
4. **Readiness.** `DatabaseReadiness` state machine (fake connector + fake clock tests),
   `GET /readiness`, `GET /system/schema`, and an endpoint filter that answers data endpoints with the
   `503` codes until `Ready` (#126 API part, #130 first criterion).
5. **Search reads.** `GET /searches` (filter, keyset page) and `GET /searches/{id}` with `ETag`.
   OpenAPI document regenerated. (#60 read side, #133 for searches.)
6. **Search writes.** `POST /searches` (201 + `Location`), `PUT /searches/{id}`,
   `POST …/activate`, `…/deactivate`, `DELETE`, all with `If-Match` (428/412). (#70 wired, #132.)
7. **`ApiClient`.** New project `Wolfgang.Barefoot.ApiClient`: `ApiClient.Create(HttpClient, ITokenProvider)`,
   the search client implementing `ISearchService`, `[Operation]` + coverage test, the revision check,
   the retry rules of ADR 0010 §7. (#134, #135, #136.)
8. **Contract tests.** New project (name in **choice C**) on `WebApplicationFactory` + SQLite, driving
   the real `ApiClient` through every search operation, the 401/403/404/412/428/503 mappings.

Slices 1–4 have no endpoint a user would see; 5–8 are the first visible feature. Each is a few hundred
lines at most; slice 6 may split into create/update and status changes if it grows.

## Decisions (Chris, 2026-12-09)

- **A. Caller before Entra:** a **local sign-in scheme**, on only when `Auth:Mode` is `Local` **and** the
  environment is `Development`; every request is signed in as `UnassignedCaller` (Admin). Any other
  environment with `Local` refuses to start. Entra (`Microsoft.Identity.Web`) replaces it in a later slice.
  *Not chosen:* wiring Entra now (nothing could be tried before the app registration and a test tenant exist).
- **B. Readiness first:** `DatabaseReadiness` and the `503` gate (slice 4) land before any data endpoint.
  *Not chosen:* endpoints first, gate retrofitted.
- **C. Contract-test project:** `Wolfgang.Barefoot.Api.Tests.Contract`. *Not chosen:* `.Tests.Integration`.
- **D. Base:** the stack starts on #584 (`api/61-endpoint-access`), after stack 581 and #583 merged into
  `develop`.
