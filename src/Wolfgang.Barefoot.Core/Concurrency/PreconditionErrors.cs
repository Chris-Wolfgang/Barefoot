using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Concurrency;

/// <summary>
/// The error codes of a change that does not say, or says wrongly, which version of the row it
/// changes (ADR 0012 §3).
/// </summary>
public static class PreconditionErrors
{
    /// <summary>A change or a delete came without <c>If-Match</c>, or with <c>*</c>.</summary>
    public static readonly ErrorCode Required =
        new("precondition.required", 428, "Say which version you are changing: send If-Match with the ETag you read.", ErrorSeverity.Warning);

    /// <summary>
    /// The row is no longer at the version the caller read: someone else changed it. The caller
    /// reloads and tries again.
    /// </summary>
    public static readonly ErrorCode Failed =
        new("precondition.failed", 412, "It was changed since you read it. Reload it and try again.", ErrorSeverity.Warning);
}
