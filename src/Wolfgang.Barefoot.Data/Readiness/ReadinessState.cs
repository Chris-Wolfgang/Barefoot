namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>Where the API stands with its database (ADR 0001 §2).</summary>
public enum ReadinessState
{
    /// <summary>Nothing has asked yet; the first request starts a probe.</summary>
    Unknown = 0,

    /// <summary>A probe is in flight; the serverless database may be resuming.</summary>
    Waking = 1,

    /// <summary>The database answered and its schema is the one this build expects.</summary>
    Ready = 2,

    /// <summary>The monthly free allowance is used up, until <see cref="DatabaseReadiness.ResetsAtUtc"/>.</summary>
    QuotaExhausted = 3,

    /// <summary>The database lacks migrations this build ships; <c>bf-maint migrate</c> applies them.</summary>
    MissingMigration = 4,

    /// <summary>The database has migrations this build does not know; a matching build must be deployed.</summary>
    NewerSchema = 5,

    /// <summary>The probe failed within the retry budget; <see cref="DatabaseReadiness.LastError"/> says why.</summary>
    Unavailable = 6,
}
