using Wolfgang.AuditTrail;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An audit user provider that always names the same user, for tests of what the audit trail
/// writes about who made a change.
/// </summary>
public sealed class FixedAuditUserProvider : IAuditUserProvider
{
    private readonly AuditUser _user;



    /// <summary>
    /// Makes a provider that names <paramref name="user"/>.
    /// </summary>
    /// <param name="user">The user every change is made for.</param>
    public FixedAuditUserProvider(AuditUser user)
    {
        _user = user;
    }



    /// <inheritdoc />
    public AuditUser GetCurrentUser()
    {
        return _user;
    }
}
