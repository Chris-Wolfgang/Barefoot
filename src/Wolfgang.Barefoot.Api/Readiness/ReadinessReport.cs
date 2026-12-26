using System.Globalization;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Readiness;

/// <summary>
/// What <see cref="DatabaseReadiness"/> tells a caller: the <c>503</c> code and message of each state
/// that is not ready (API-CONVENTIONS, Readiness), and the answer of <c>GET /readiness</c>.
/// </summary>
internal static class ReadinessReport
{
    /// <summary>
    /// The code of <paramref name="readiness"/>'s state and its message, or <see langword="null"/>
    /// when it is <see cref="ReadinessState.Ready"/>. <see cref="ReadinessState.Unknown"/> reads as
    /// <see cref="ReadinessState.Waking"/>: a request that finds it starts the probe.
    /// </summary>
    public static (ErrorCode Code, string Message)? ErrorOf(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        return ErrorIn(readiness.Snapshot());
    }



    /// <summary>
    /// What a data endpoint refuses with in <paramref name="readiness"/>'s state (the code and message of
    /// <see cref="ErrorOf"/>), or <see langword="null"/> when it is <see cref="ReadinessState.Ready"/>.
    /// </summary>
    public static ErrorCodeException? RefusalOf(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        return RefusalIn(readiness.Snapshot());
    }



    /// <summary>The answer of <c>GET /readiness</c> for <paramref name="readiness"/> as it stands.</summary>
    public static ReadinessResponse ResponseOf(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        return ResponseIn(readiness.Snapshot());
    }



    /// <summary>The code and message of <see cref="RefusalIn"/>.</summary>
    public static (ErrorCode Code, string Message)? ErrorIn(ReadinessSnapshot snapshot)
    {
        return RefusalIn(snapshot) is { } refusal
            ? (refusal.Code, refusal.Message)
            : null;
    }



    /// <summary>
    /// What a data endpoint refuses with in the state of <paramref name="snapshot"/>, built from that one
    /// reading only. A state that lacks the value it needs reads as <see cref="ReadinessState.Unavailable"/>.
    /// </summary>
    public static ErrorCodeException? RefusalIn(ReadinessSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        return Settled(snapshot) switch
        {
            { State: ReadinessState.Ready } => null,
            { State: ReadinessState.QuotaExhausted, ResetsAtUtc: { } resetsAt } => new ErrorCodeException(DatabaseErrors.QuotaExhausted, resetsAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)),
            { State: ReadinessState.MissingMigration, Schema: { } schema } => new ErrorCodeException(DatabaseErrors.MissingMigration, string.Join(", ", schema.Pending)),
            { State: ReadinessState.NewerSchema } => new ErrorCodeException(DatabaseErrors.NewerSchema),
            { State: ReadinessState.Unknown or ReadinessState.Waking } => new ErrorCodeException(DatabaseErrors.Waking),
            _ => new ErrorCodeException(DatabaseErrors.Unavailable),
        };
    }



    /// <summary>The answer of <c>GET /readiness</c> for <paramref name="snapshot"/>, built from that one reading only.</summary>
    public static ReadinessResponse ResponseIn(ReadinessSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var settled = Settled(snapshot);
        var error = ErrorIn(settled);

        return new ReadinessResponse
        (
            (ReadinessStatus)(int)settled.State,
            error?.Code.Name,
            error?.Message,
            settled.Attempts,
            settled.Elapsed.TotalSeconds,
            settled.ResetsAtUtc,
            settled is { State: ReadinessState.MissingMigration, Schema: { } schema } ? schema.Pending : []
        );
    }



    /// <summary>
    /// <paramref name="snapshot"/>, or <see cref="ReadinessState.Unavailable"/> in its place when its state
    /// lacks the value that state is reported with: a reset time for <see cref="ReadinessState.QuotaExhausted"/>,
    /// a schema for <see cref="ReadinessState.MissingMigration"/>.
    /// </summary>
    private static ReadinessSnapshot Settled(ReadinessSnapshot snapshot)
    {
        return snapshot is { State: ReadinessState.QuotaExhausted, ResetsAtUtc: null }
            or { State: ReadinessState.MissingMigration, Schema: null }
            ? snapshot with { State = ReadinessState.Unavailable }
            : snapshot;
    }
}
