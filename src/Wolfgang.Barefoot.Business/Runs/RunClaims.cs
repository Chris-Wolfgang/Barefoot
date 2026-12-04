using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Hands the work of a run to a worker, one piece at a time (ADR 0003; DESIGN §5). The API sets
/// every lease: its length is <c>run.lease_seconds</c>, and the worker does not choose it.
/// </summary>
public sealed class RunClaims
{
    private readonly IRunStore _store;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The runs.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    public RunClaims
    (
        IRunStore store,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _settings = settings;
        _clock = clock;
    }



    /// <summary>
    /// Leases the next room lookup of the run, in run order, or returns <see langword="null"/> when
    /// none is left to claim.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="request">Who claims.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentException">The request does not name the worker.</exception>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such run.
    /// <see cref="RunErrors.NotInProgress"/>: the run is finished.
    /// </exception>
    public async Task<ClaimedLookup?> ClaimLookupAsync
    (
        Guid runId,
        ClaimRequest request,
        CancellationToken cancellationToken
    )
    {
        var claim = await ClaimOfAsync(runId, request, cancellationToken).ConfigureAwait(false);

        return await _store
            .ClaimLookupAsync(claim, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Leases the next flight set of the run, or returns <see langword="null"/> when none is left
    /// to claim.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="request">Who claims.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentException">The request does not name the worker.</exception>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such run.
    /// <see cref="RunErrors.NotInProgress"/>: the run is finished.
    /// </exception>
    public async Task<ClaimedFlightSet?> ClaimFlightSetAsync
    (
        Guid runId,
        ClaimRequest request,
        CancellationToken cancellationToken
    )
    {
        var claim = await ClaimOfAsync(runId, request, cancellationToken).ConfigureAwait(false);

        return await _store
            .ClaimFlightSetAsync(claim, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// The claim a request stands for, once the run is known to be in progress.
    /// </summary>
    /// <exception cref="ArgumentException">The request does not name the worker.</exception>
    /// <exception cref="ErrorCodeException">There is no such run, or the run is finished.</exception>
    private async Task<WorkClaim> ClaimOfAsync
    (
        Guid runId,
        ClaimRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Worker))
        {
            throw new ArgumentException("A claim needs the name of the worker.", nameof(request));
        }

        var status = await _store
            .ReadStatusAsync(runId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.NotFound, runId);

        if (status != RunStatus.InProgress)
        {
            throw new ErrorCodeException(RunErrors.NotInProgress, runId);
        }

        var leaseSeconds = await _settings
            .GetAsync(RunSettings.LeaseSeconds, cancellationToken)
            .ConfigureAwait(false);
        var now = _clock.GetUtcNow();

        return new WorkClaim(runId, RunText.Within(request.Worker, RunText.MaxNameLength), now, now.AddSeconds(leaseSeconds));
    }
}
