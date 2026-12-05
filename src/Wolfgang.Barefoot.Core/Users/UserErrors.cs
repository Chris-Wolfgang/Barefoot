using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// The error codes of the people who have signed in (ADR 0004 §8).
/// </summary>
public static class UserErrors
{
    /// <summary>Nobody with that id has signed in. Its argument is the id.</summary>
    public static readonly ErrorCode NotFound =
        new("user.not_found", 404, "There is no person {0}.");



    /// <summary>
    /// The terms a person accepted are not the version in force (ADR 0008 §6). Its arguments are
    /// the version given and the version in force.
    /// </summary>
    public static readonly ErrorCode TermsVersionNotCurrent = new
    (
        "user.terms_version_not_current",
        422,
        "Version {0} of the terms is not the one in force. Reload the page and read version {1}.",
        ErrorSeverity.Warning
    );
}
