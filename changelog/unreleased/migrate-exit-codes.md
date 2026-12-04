type: docs

`docs/MIGRATE.md` gives exit codes 10 and 11 to every tool, not to `bf-maint migrate` alone: `assign-owner` and `verify-schema` also exit 11 on a database behind the build (ADR 0018).
