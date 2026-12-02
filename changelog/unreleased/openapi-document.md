type: feature

The API serves its OpenAPI document at `/openapi/v0.json`, and a copy is committed at `docs/api/openapi-v0.json`. A test fails when the two differ, so every change to the contract shows in review. The document carries the contract version and the contract revision (`x-contract-revision`). To change it, run the API tests with `BAREFOOT_UPDATE_OPENAPI=1` and commit the result.
