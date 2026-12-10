using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Readiness;

/// <summary>
/// Tells the host's <see cref="DatabaseReadiness"/> when a connection could not be opened, so a ready
/// host probes again on the next request (ADR 0001 §2: it "re-probes after any connection loss").
/// </summary>
/// <remarks>
/// A failure during a probe changes nothing: the state is <see cref="ReadinessState.Waking"/> then,
/// and <see cref="DatabaseReadiness.ConnectionLost"/> only acts on <see cref="ReadinessState.Ready"/>.
/// </remarks>
internal sealed class ConnectionLossReporter : DbConnectionInterceptor
{
    private readonly DatabaseReadiness _readiness;



    /// <summary>Makes the reporter of the host's <paramref name="readiness"/>.</summary>
    public ConnectionLossReporter(DatabaseReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);

        _readiness = readiness;
    }



    /// <inheritdoc />
    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
    {
        _readiness.ConnectionLost();
    }



    /// <inheritdoc />
    public override Task ConnectionFailedAsync
    (
        DbConnection connection,
        ConnectionErrorEventData eventData,
        CancellationToken cancellationToken = default
    )
    {
        _readiness.ConnectionLost();

        return Task.CompletedTask;
    }
}
