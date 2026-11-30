using Wolfgang.AuditTrail;

namespace Wolfgang.Barefoot.Data.Audit;

/// <summary>
/// Names an application as the one that made a change, for work nobody is signed in for: a
/// maintenance verb, a scheduled job (docs/DATABASE-CONVENTIONS.md, Audit). The audit row's
/// <c>user_id</c> is the application; <c>on_behalf_of</c> stays empty.
/// </summary>
public sealed class SystemAuditUserProvider : IAuditUserProvider
{
    /// <summary>The most characters an application's name may have: the width of <c>audit_header.user_id</c>.</summary>
    public const int MaxNameLength = 256;

    private readonly AuditUser _user;



    /// <summary>
    /// Makes a provider that always names <paramref name="application"/>.
    /// </summary>
    /// <param name="application">The application's name, for example <c>bf-maint</c>.</param>
    /// <exception cref="ArgumentException">The name is empty, only spaces, or too long for the column.</exception>
    public SystemAuditUserProvider(string application)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(application);

        if (application.Length > MaxNameLength)
        {
            throw new ArgumentException($"An application's name has at most {MaxNameLength} characters.", nameof(application));
        }

        _user = new AuditUser(application);
    }



    /// <inheritdoc />
    public AuditUser GetCurrentUser()
    {
        return _user;
    }
}
