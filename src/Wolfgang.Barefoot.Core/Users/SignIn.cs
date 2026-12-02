using Wolfgang.Barefoot.Contracts.Users;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// What a sign-in says about the person who made it (ADR 0005): the facts the directory gave.
/// </summary>
/// <param name="Oid">The person's object id in the directory.</param>
/// <param name="DisplayName">Their name.</param>
/// <param name="Email">Their e-mail address.</param>
/// <param name="Role">The role they signed in with.</param>
public sealed record SignIn
(
    Guid Oid,
    string DisplayName,
    string Email,
    UserRole Role
)
{
    /// <summary>
    /// How many adults a new search starts with for a person who has not chosen: two, the party
    /// most stays are for.
    /// </summary>
    public const int FirstDefaultAdultCount = 2;
}
