type: feature

An Admin can mark an Open issue resolved by hand with `POST /api/v0/issues/{id}/resolve` and an optional note (at most 500 characters). Only a kind that nothing resolves on its own may be resolved this way, today the airfare below zero; any other kind answers `409 issue.resolves_itself`. The issue leaves every Admin's list, and the row keeps who resolved it, when and the note. Callers without the new `issues.resolve` permission (every role but Admin) are refused with `403`. The API client calls it as `IssueClient.ResolveAsync`.
