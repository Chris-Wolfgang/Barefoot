using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// An Admin sets the time zone of an airport the bundled lookup did not know, which puts right the
/// Open issue raised about it (DESIGN §7).
/// </summary>
public sealed class AirportZones
{
    private readonly IReferenceDataStore _store;

    private readonly IIssueStore _issues;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The reference data.</param>
    /// <param name="issues">The Open issues, one of which a zone can put right.</param>
    /// <param name="clock">Tells when the issue was put right.</param>
    public AirportZones(IReferenceDataStore store, IIssueStore issues, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _issues = issues;
        _clock = clock;
    }



    /// <summary>
    /// Sets an airport's time zone, at the version it was read at, and resolves every Open issue
    /// that says the airport has none. Only an Admin may call it; the endpoint checks that.
    /// </summary>
    /// <param name="id">The airport's id.</param>
    /// <param name="version">The version the airport was read at.</param>
    /// <param name="request">The zone as entered.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The airport as stored, with its new version.</returns>
    /// <exception cref="ErrorCodeException">
    /// What <see cref="AirportZone.Of"/> refuses; <see cref="ReferenceErrors.AirportNotFound"/>: there
    /// is no such airport; <see cref="PreconditionErrors.Failed"/>: the airport has changed since
    /// <paramref name="version"/>.
    /// </exception>
    public async Task<AirportResponse> SetAsync
    (
        Guid id,
        long version,
        SetAirportTimeZoneRequest request,
        CancellationToken cancellationToken
    )
    {
        var timeZoneId = AirportZone.Of(request);

        var write = await _store
            .ChangeAirportZoneAsync(id, version, timeZoneId, cancellationToken)
            .ConfigureAwait(false);

        var airport = write.Outcome switch
        {
            ReferenceWriteOutcome.Done => write.Value!,
            ReferenceWriteOutcome.NotFound => throw new ErrorCodeException(ReferenceErrors.AirportNotFound, id),
            _ => throw new ErrorCodeException(PreconditionErrors.Failed),
        };

        await _issues
            .ResolveAsync(IssueKind.AirportWithoutTimeZone, id, _clock.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return airport;
    }
}
