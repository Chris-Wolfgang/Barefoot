using Microsoft.EntityFrameworkCore;
using Wolfgang.AuditTrail;

namespace Wolfgang.Barefoot.Data.Audit;

/// <summary>
/// Turns the audit trail on for a context (Barefoot#64): every change to an audited entity is
/// written to <c>audit_header</c> and <c>audit_detail</c> in the same transaction as the change.
/// </summary>
public static class AuditTrailExtensions
{
    /// <summary>
    /// Adds the interceptor of <c>Wolfgang.AuditTrail</c> to the options, with the table names of
    /// Barefoot's model.
    /// </summary>
    /// <typeparam name="TBuilder">The type of the options builder.</typeparam>
    /// <param name="optionsBuilder">The options of the context.</param>
    /// <param name="userProvider">Says who makes the changes: the application, and the person when there is one.</param>
    /// <param name="clock">Tells when a change was made.</param>
    /// <remarks>
    /// The interceptor opens a transaction of its own when a save has something to audit and none is
    /// open. A context whose provider retries on failure must open the transaction inside its
    /// execution strategy before it saves; the interceptor refuses otherwise.
    /// </remarks>
    public static TBuilder UseAuditTrail<TBuilder>
    (
        this TBuilder optionsBuilder,
        IAuditUserProvider userProvider,
        TimeProvider clock
    )
        where TBuilder : DbContextOptionsBuilder
    {
        ArgumentNullException.ThrowIfNull(optionsBuilder);
        // Stryker disable once Statement : the interceptor's constructor refuses a missing user provider with the same ArgumentNullException for 'userProvider', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(userProvider);
        ArgumentNullException.ThrowIfNull(clock);

        var interceptor = new AuditSaveChangesInterceptor
        (
            userProvider,
            AuditTables.NewOptions(),
            bulkWriter: null,
            clock,
            guidProvider: null
        );

        optionsBuilder.AddInterceptors(interceptor);

        return optionsBuilder;
    }
}
