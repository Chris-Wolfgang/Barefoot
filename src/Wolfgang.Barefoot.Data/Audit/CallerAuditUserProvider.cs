using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Data.Audit;

/// <summary>
/// Names who made a change when a person may be signed in (ADR 0005; Barefoot#64): the audit
/// row's <c>user_id</c> is the application that called, and <c>on_behalf_of</c> is the signed-in
/// person when there is one.
/// </summary>
public sealed class CallerAuditUserProvider : IAuditUserProvider
{
    private readonly string _application;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes a provider for one application.
    /// </summary>
    /// <param name="application">The application's name, for example <c>bf-api</c>.</param>
    /// <param name="caller">Who the work is done for; it is asked on every save.</param>
    /// <exception cref="ArgumentException">The name is empty, only spaces, or too long for the column.</exception>
    public CallerAuditUserProvider(string application, ICaller caller)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        ArgumentNullException.ThrowIfNull(caller);

        if (application.Length > SystemAuditUserProvider.MaxNameLength)
        {
            throw new ArgumentException
            (
                $"An application's name has at most {SystemAuditUserProvider.MaxNameLength} characters.",
                nameof(application)
            );
        }

        _application = application;
        _caller = caller;
    }



    /// <inheritdoc />
    public AuditUser GetCurrentUser()
    {
        return new AuditUser(_application, _caller.PersonId?.ToString("D"));
    }
}
