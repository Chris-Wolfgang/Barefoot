type: feature

Each permission is an authorization policy (`permission:<name>`) met through the role table, and an endpoint asks for one with `RequirePermission(Permissions.X)`. The endpoint-access check now accepts only a permission policy or `AllowAnonymous()`.
