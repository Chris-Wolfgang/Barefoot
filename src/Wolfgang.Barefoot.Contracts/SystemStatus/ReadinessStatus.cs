namespace Wolfgang.Barefoot.Contracts.SystemStatus;

/// <summary>Where the API stands with its database (ADR 0001 §2).</summary>
public enum ReadinessStatus
{
    /// <summary>Nothing has asked yet.</summary>
    Unknown = 0,

    /// <summary>The database is being reached; it may be resuming.</summary>
    Waking = 1,

    /// <summary>The database answers and its schema is the expected one.</summary>
    Ready = 2,

    /// <summary>The monthly free allowance is used up until <see cref="ReadinessResponse.ResetsAtUtc"/>.</summary>
    QuotaExhausted = 3,

    /// <summary>The database lacks migrations; <see cref="ReadinessResponse.PendingMigrations"/> names them.</summary>
    MissingMigration = 4,

    /// <summary>The database is newer than this build.</summary>
    NewerSchema = 5,

    /// <summary>The database cannot be reached.</summary>
    Unavailable = 6,
}
