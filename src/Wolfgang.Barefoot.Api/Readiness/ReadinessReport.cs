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
        return RefusalOf(readiness) is { } refusal
            ? (refusal.Code, refusal.Message)
            : null;
    }



    /// <summary>
    /// What a data endpoint refuses with in <paramref name="readiness"/>'s state (the code and message of
    /// <see cref="ErrorOf"/>), or <see langword="null"/> when it is <see cref="ReadinessState.Ready"/>.
    /// </summary>
    public static ErrorCodeException? RefusalOf(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        return readiness.State switch
        {
            ReadinessState.Ready => null,
            ReadinessState.QuotaExhausted => new ErrorCodeException(DatabaseErrors.QuotaExhausted, readiness.ResetsAtUtc!.Value.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)),
            ReadinessState.MissingMigration => new ErrorCodeException(DatabaseErrors.MissingMigration, string.Join(", ", readiness.Schema!.Pending)),
            ReadinessState.NewerSchema => new ErrorCodeException(DatabaseErrors.NewerSchema),
            ReadinessState.Unavailable => new ErrorCodeException(DatabaseErrors.Unavailable),
            _ => new ErrorCodeException(DatabaseErrors.Waking),
        };
    }



    /// <summary>The answer of <c>GET /readiness</c> for <paramref name="readiness"/> as it stands.</summary>
    public static ReadinessResponse ResponseOf(DatabaseReadiness readiness)
    {
        var error = ErrorOf(readiness);

        return new ReadinessResponse
        (
            (ReadinessStatus)(int)readiness.State,
            error?.Code.Name,
            error?.Message,
            readiness.Attempts,
            readiness.Elapsed.TotalSeconds,
            readiness.ResetsAtUtc,
            readiness.State == ReadinessState.MissingMigration ? readiness.Schema!.Pending : []
        );
    }
}
