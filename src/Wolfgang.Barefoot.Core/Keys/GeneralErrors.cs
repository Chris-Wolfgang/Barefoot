namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// The error codes that belong to no one part of the application: a failure nobody foresaw, and a
/// caller who may not call (ADR 0012 §1; ADR 0005).
/// </summary>
public static class GeneralErrors
{
    /// <summary>
    /// Something failed that no code names. The one argument is the trace id, which is all the caller
    /// is told: what went wrong is in the log, under the same id.
    /// </summary>
    public static readonly ErrorCode Internal =
        new("internal.error", 500, "Something went wrong on our side. Quote the trace id {0} when you report it.");

    /// <summary>The caller sent no valid token.</summary>
    public static readonly ErrorCode NotSignedIn =
        new("auth.not_signed_in", 401, "Sign in to continue.", ErrorSeverity.Warning);

    /// <summary>
    /// The caller lacks the permission the endpoint declares. It is decided before any row is looked
    /// up, so it says nothing about the data.
    /// </summary>
    public static readonly ErrorCode Forbidden =
        new("auth.forbidden", 403, "You are not allowed to do that.", ErrorSeverity.Warning);
}
