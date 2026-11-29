type: feature

`bf-maint` recognises a used-up monthly free allowance of the database: it says when the database is back and exits `QuotaExhausted` (9), not `DatabaseUnavailable` (8). The settings `Database:FreeQuotaErrorNumbers` and `Database:FreeQuotaMessagePattern` say what such a failure looks like.
