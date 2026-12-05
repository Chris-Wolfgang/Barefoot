namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// The error codes that belong to no one part of the application: a failure nobody foresaw, a
/// caller who may not call, and a request no route can take (ADR 0012 §1; ADR 0005).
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

    /// <summary>The request could not be read: a body that is not what the route takes, or a value the route cannot parse.</summary>
    public static readonly ErrorCode Malformed =
        new("request.malformed", 400, "The request could not be read. Check what was sent.", ErrorSeverity.Warning);

    /// <summary>No route answers at the address that was called.</summary>
    public static readonly ErrorCode NoSuchRoute =
        new("request.no_such_route", 404, "There is nothing at this address.", ErrorSeverity.Warning);

    /// <summary>The address exists but does not take the method it was called with.</summary>
    public static readonly ErrorCode MethodNotAllowed =
        new("request.method_not_allowed", 405, "This address does not take that method.", ErrorSeverity.Warning);
}
