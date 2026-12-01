type: internal

`Data` turns what the schema probe found into what a caller is told (`SchemaReport`): the current and expected schema and whether they match (`SchemaResponse`, new in `Contracts`), and a refusal with `database.missing_migration` or `database.newer_schema` when they do not. No endpoint uses it yet.
