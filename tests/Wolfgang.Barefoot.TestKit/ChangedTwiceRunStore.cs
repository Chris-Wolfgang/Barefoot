using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="InMemoryRunStore"/> whose every write of a result is refused, though the work reads
/// the same before and after it: the row changed after the caller read it and changed back before
/// the caller read it again.
/// </summary>
public sealed class ChangedTwiceRunStore : IRunStore
{
    /// <summary>The store every other call goes to, to hold runs and the attempts of their work.</summary>
    public InMemoryRunStore Inner { get; } = new();



    /// <inheritdoc />
    public Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken)
    {
        return Inner.ReadActiveSearchesAsync(cancellationToken);
    }



    /// <inheritdoc />
    public Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken)
    {
        return Inner.ReadLastRunAsync(cancellationToken);
    }



    /// <inheritdoc />
    public Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken)
    {
        return Inner.CreateAsync(run, cancellationToken);
    }



    /// <inheritdoc />
    public Task<RunStatus?> ReadStatusAsync(Guid runId, CancellationToken cancellationToken)
    {
        return Inner.ReadStatusAsync(runId, cancellationToken);
    }



    /// <inheritdoc />
    public Task<ClaimedLookup?> ClaimLookupAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        return Inner.ClaimLookupAsync(claim, cancellationToken);
    }



    /// <inheritdoc />
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        return Inner.ClaimFlightSetAsync(claim, cancellationToken);
    }



    /// <inheritdoc />
    public Task<RunWork> ReadWorkAsync(Guid runId, CancellationToken cancellationToken)
    {
        return Inner.ReadWorkAsync(runId, cancellationToken);
    }



    /// <inheritdoc />
    public Task CloseAsync(RunClosure closure, CancellationToken cancellationToken)
    {
        return Inner.CloseAsync(closure, cancellationToken);
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadLookupAttemptAsync
    (
        Guid runId,
        Guid requestId,
        CancellationToken cancellationToken
    )
    {
        return Inner.ReadLookupAttemptAsync(runId, requestId, cancellationToken);
    }



    /// <inheritdoc />
    /// <remarks>Always refused, with nothing stored.</remarks>
    public Task<bool> StoreRoomsAsync(RoomsToStore rooms, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(false);
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadFlightSetAttemptAsync
    (
        Guid runId,
        Guid flightSetId,
        CancellationToken cancellationToken
    )
    {
        return Inner.ReadFlightSetAttemptAsync(runId, flightSetId, cancellationToken);
    }



    /// <inheritdoc />
    /// <remarks>Always refused, with nothing stored.</remarks>
    public Task<bool> StoreFlightsAsync(FlightsToStore flights, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flights);
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(false);
    }



    /// <inheritdoc />
    public Task ReopenAsync
    (
        Guid runId,
        DateTimeOffset resumedUtc,
        CancellationToken cancellationToken
    )
    {
        return Inner.ReopenAsync(runId, resumedUtc, cancellationToken);
    }
}
