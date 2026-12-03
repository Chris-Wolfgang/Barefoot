using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.SystemStatus;

/// <summary>
/// The error codes a data endpoint answers with while the database is not ready (ADR 0001;
/// docs/API-CONVENTIONS.md, Readiness). Each is a <c>503</c>: the caller may try again.
/// </summary>
public static class DatabaseErrors
{
    private const int NotReady = 503;



    /// <summary>The serverless database is resuming.</summary>
    public static readonly ErrorCode Waking =
        new("database.waking", NotReady, "Warming up. Please wait…", ErrorSeverity.Warning);

    /// <summary>The monthly free allowance is used up. Its argument is the instant it resets.</summary>
    public static readonly ErrorCode QuotaExhausted =
        new("database.quota_exhausted", NotReady, "The database's free allowance for this month is used up. It resets at {0}.");

    /// <summary>The database is behind this build. Its argument is the migrations that are missing.</summary>
    public static readonly ErrorCode MissingMigration =
        new("database.missing_migration", NotReady, "Missing migration: {0}. Run `bf-maint migrate`.");

    /// <summary>The database is ahead of this build. Nothing is read or written.</summary>
    public static readonly ErrorCode NewerSchema =
        new("database.newer_schema", NotReady, "The database is newer than this build. Deploy the matching API version.");

    /// <summary>The database cannot be reached and the retry budget is spent.</summary>
    public static readonly ErrorCode Unavailable =
        new("database.unavailable", NotReady, "The database cannot be reached.");
}
