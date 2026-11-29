using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Wolfgang.Barefoot.Data.Readiness;

/// <summary>
/// Keeps what the last failed attempt to open a connection threw. EF's own check of whether a
/// database can be reached answers yes or no and drops the exception; a host that must tell a
/// used-up allowance from an unreachable server (<see cref="FreeQuotaClassifier"/>) reads it here.
/// </summary>
/// <remarks>
/// A host adds one recorder to the options of its context with <c>AddInterceptors</c>, and finds it
/// again with <see cref="Of"/>.
/// </remarks>
public sealed class ConnectionFailureRecorder : DbConnectionInterceptor
{
    private volatile Exception? _last;



    /// <summary>
    /// What the last failed attempt threw, or <see langword="null"/> when no attempt has failed.
    /// </summary>
    public Exception? Last => _last;



    /// <summary>
    /// The recorder in the options of <paramref name="context"/>, or <see langword="null"/> when they
    /// have none.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> is <see langword="null"/>.</exception>
    public static ConnectionFailureRecorder? Of(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context
            .GetService<IDbContextOptions>()
            .FindExtension<CoreOptionsExtension>()?
            .Interceptors?
            .OfType<ConnectionFailureRecorder>()
            .FirstOrDefault();
    }



    /// <inheritdoc />
    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
    {
        ArgumentNullException.ThrowIfNull(eventData);

        _last = eventData.Exception;
    }



    /// <inheritdoc />
    public override Task ConnectionFailedAsync
    (
        DbConnection connection,
        ConnectionErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(eventData);

        _last = eventData.Exception;

        return Task.CompletedTask;
    }
}
