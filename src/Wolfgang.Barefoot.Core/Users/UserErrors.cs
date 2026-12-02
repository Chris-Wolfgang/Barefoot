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
}
