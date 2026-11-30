using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The run store held in memory, for tests of the run lifecycle. It keeps what it was asked to
/// create, so a test can look at it.
/// </summary>
public sealed class InMemoryRunStore : IRunStore
{
    private readonly List<ActiveSearch> _searches = [];

    private readonly List<NewRun> _created = [];

    private readonly Queue<ClaimedLookup> _lookups = new();

    private readonly Queue<ClaimedFlightSet> _flightSets = new();

    private readonly List<WorkClaim> _claims = [];

    private readonly List<RunClosure> _closures = [];

    private readonly List<RoomsToStore> _storedRooms = [];

    private readonly List<FlightsToStore> _storedFlights = [];

    private readonly List<(Guid RunId, DateTimeOffset ResumedUtc)> _reopened = [];



    /// <summary>The run that was started last, or <see langword="null"/> when there is none.</summary>
    public RunState? LastRun { get; set; }



    /// <summary>Every run the store was asked to create, the first one first.</summary>
    public IReadOnlyList<NewRun> Created => _created;



    /// <summary>Where the work of a run stands, whatever run is asked for. Nothing, until a test sets it.</summary>
    public RunWork Work { get; set; } = new([], [], [], []);



    /// <summary>Every ending the store was asked to write, the first one first.</summary>
    public IReadOnlyList<RunClosure> Closures => _closures;



    /// <summary>Every run the store was asked to put back in progress, with the instant, the first one first.</summary>
    public IReadOnlyList<(Guid RunId, DateTimeOffset ResumedUtc)> Reopened => _reopened;



    /// <summary>
    /// What the room lookup of every call says about its attempt, or <see langword="null"/> for "no
    /// such lookup". Storing a result puts its hash here and gives the lease back.
    /// </summary>
    public WorkAttempt? LookupAttempt { get; set; }



    /// <summary>Every result of a room lookup the store was asked to store, the first one first.</summary>
    public IReadOnlyList<RoomsToStore> StoredRooms => _storedRooms;



    /// <summary>
    /// What the flight set of every call says about its attempt, or <see langword="null"/> for "no
    /// such flight set". Storing a result puts its hash here and gives the lease back.
    /// </summary>
    public WorkAttempt? FlightSetAttempt { get; set; }



    /// <summary>Every result of a flight set the store was asked to store, the first one first.</summary>
    public IReadOnlyList<FlightsToStore> StoredFlights => _storedFlights;



    /// <summary>Every claim the store was asked for, the first one first.</summary>
    public IReadOnlyList<WorkClaim> Claims => _claims;



    /// <summary>
    /// Adds a room lookup that waits to be claimed. Lookups are handed out in the order they were
    /// added, whatever run the claim names.
    /// </summary>
    /// <param name="lookup">The lookup. Its attempt and the end of its lease are replaced when it is claimed.</param>
    public void Hold(ClaimedLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        _lookups.Enqueue(lookup);
    }



    /// <summary>
    /// Adds a flight set that waits to be claimed. Flight sets are handed out in the order they
    /// were added, whatever run the claim names.
    /// </summary>
    /// <param name="flightSet">The flight set. Its attempt and the end of its lease are replaced when it is claimed.</param>
    public void Hold(ClaimedFlightSet flightSet)
    {
        ArgumentNullException.ThrowIfNull(flightSet);

        _flightSets.Enqueue(flightSet);
    }



    /// <summary>
    /// Adds an active search. Searches are read in the order they were added.
    /// </summary>
    /// <param name="search">The search.</param>
    public void Hold(ActiveSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);

        _searches.Add(search);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ActiveSearch> held = [.. _searches];

        return Task.FromResult(held);
    }



    /// <inheritdoc />
    public Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(LastRun);
    }



    /// <inheritdoc />
    /// <remarks>The new run becomes the last run, in progress and holding no lease.</remarks>
    public Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid();

        _created.Add(run);
        LastRun = new RunState(id, RunStatus.InProgress, LatestLeaseExpiresUtc: null);

        return Task.FromResult(id);
    }



    /// <inheritdoc />
    /// <remarks>Only the last run is known.</remarks>
    public Task<RunStatus?> ReadStatusAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        RunStatus? status = LastRun?.Id == runId ? LastRun.Status : null;

        return Task.FromResult(status);
    }



    /// <inheritdoc />
    public Task<ClaimedLookup?> ClaimLookupAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        _claims.Add(claim);

        var claimed = _lookups.TryDequeue(out var next)
            ? next with { Attempt = Guid.NewGuid(), LeaseExpiresUtc = claim.LeaseExpiresUtc }
            : null;

        return Task.FromResult(claimed);
    }



    /// <inheritdoc />
    public Task<RunWork> ReadWorkAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Work);
    }



    /// <inheritdoc />
    /// <remarks>When the run is the last run, the last run takes the status of the ending and holds no lease.</remarks>
    public Task CloseAsync(RunClosure closure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(closure);
        cancellationToken.ThrowIfCancellationRequested();

        _closures.Add(closure);

        if (LastRun?.Id == closure.RunId)
        {
            LastRun = new RunState(closure.RunId, closure.Status, LatestLeaseExpiresUtc: null);
        }

        return Task.CompletedTask;
    }



    /// <inheritdoc />
    /// <remarks>When the run is the last run, the last run is in progress again and holds no lease.</remarks>
    public Task ReopenAsync
    (
        Guid runId,
        DateTimeOffset resumedUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _reopened.Add((runId, resumedUtc));

        if (LastRun?.Id == runId)
        {
            LastRun = new RunState(runId, RunStatus.InProgress, LatestLeaseExpiresUtc: null);
        }

        return Task.CompletedTask;
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadLookupAttemptAsync
    (
        Guid runId,
        Guid requestId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(LookupAttempt);
    }



    /// <inheritdoc />
    public Task StoreRoomsAsync(RoomsToStore rooms, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        cancellationToken.ThrowIfCancellationRequested();

        _storedRooms.Add(rooms);
        LookupAttempt = new WorkAttempt(LookupAttempt?.Attempt, LeaseExpiresUtc: null, rooms.ResultSha256);

        return Task.CompletedTask;
    }



    /// <inheritdoc />
    public Task<WorkAttempt?> ReadFlightSetAttemptAsync
    (
        Guid runId,
        Guid flightSetId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(FlightSetAttempt);
    }



    /// <inheritdoc />
    public Task StoreFlightsAsync(FlightsToStore flights, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flights);
        cancellationToken.ThrowIfCancellationRequested();

        _storedFlights.Add(flights);
        FlightSetAttempt = new WorkAttempt(FlightSetAttempt?.Attempt, LeaseExpiresUtc: null, flights.ResultSha256);

        return Task.CompletedTask;
    }



    /// <inheritdoc />
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        _claims.Add(claim);

        var claimed = _flightSets.TryDequeue(out var next)
            ? next with { Attempt = Guid.NewGuid(), LeaseExpiresUtc = claim.LeaseExpiresUtc }
            : null;

        return Task.FromResult(claimed);
    }
}
