using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The run store held in memory, for tests of the run lifecycle. It keeps what it was asked to
/// create, so a test can look at it.
/// </summary>
/// <remarks>
/// Like the real store it knows each run, each room lookup and each flight set by its id: it
/// answers nothing for an id it does not hold, and refuses to claim from, end or reopen a run it
/// does not know. Unlike the real store it hands out waiting work in the order it was added, hands
/// each piece out once, and (but for a run it created) is told where the work of a run stands
/// rather than working it out.
/// </remarks>
public sealed class InMemoryRunStore : IRunStore
{
    private static readonly RunWork NoWork = new([], [], [], []);

    private readonly List<ActiveSearch> _searches = [];

    private readonly List<NewRun> _created = [];

    private readonly Dictionary<Guid, RunState> _runs = [];

    private readonly Dictionary<Guid, RunWork> _work = [];

    private readonly List<(Guid RunId, ClaimedLookup Lookup)> _lookups = [];

    private readonly List<(Guid RunId, ClaimedFlightSet FlightSet)> _flightSets = [];

    private readonly Dictionary<(Guid RunId, Guid RequestId), WorkAttempt> _lookupAttempts = [];

    private readonly Dictionary<(Guid RunId, Guid FlightSetId), WorkAttempt> _flightSetAttempts = [];

    private readonly List<WorkClaim> _claims = [];

    private readonly List<RunClosure> _closures = [];

    private readonly List<RoomsToStore> _storedRooms = [];

    private readonly List<FlightsToStore> _storedFlights = [];

    private readonly List<(Guid RunId, DateTimeOffset ResumedUtc)> _reopened = [];

    private Guid? _lastRunId;



    /// <summary>The run that was started last, or <see langword="null"/> when there is none.</summary>
    public RunState? LastRun => _lastRunId is { } id ? _runs[id] : null;



    /// <summary>Every run the store was asked to create, the first one first.</summary>
    public IReadOnlyList<NewRun> Created => _created;



    /// <summary>
    /// What <see cref="CreateAsync"/> throws in place of creating the run, as the real store does
    /// when another start wins the race or the save fails; <see langword="null"/> creates it.
    /// </summary>
    public Exception? CreateFailure { get; set; }



    /// <summary>Every ending the store was asked to write and wrote, the first one first.</summary>
    public IReadOnlyList<RunClosure> Closures => _closures;



    /// <summary>Every run the store put back in progress, with the instant, the first one first.</summary>
    public IReadOnlyList<(Guid RunId, DateTimeOffset ResumedUtc)> Reopened => _reopened;



    /// <summary>Every result of a room lookup the store stored, the first one first.</summary>
    public IReadOnlyList<RoomsToStore> StoredRooms => _storedRooms;



    /// <summary>Every result of a flight set the store stored, the first one first.</summary>
    public IReadOnlyList<FlightsToStore> StoredFlights => _storedFlights;



    /// <summary>Every claim the store was asked for in a run it knows, the first one first.</summary>
    public IReadOnlyList<WorkClaim> Claims => _claims;



    /// <summary>
    /// Adds a run, or replaces the run with the same id. It becomes the run that was started last.
    /// </summary>
    /// <param name="run">The run as it stands.</param>
    public void Hold(RunState run)
    {
        ArgumentNullException.ThrowIfNull(run);

        _runs[run.Id] = run;
        _lastRunId = run.Id;
    }



    /// <summary>
    /// Adds a room lookup of a run that waits to be claimed. The lookups of a run are handed out in
    /// the order they were added, each one once. Until it is claimed the lookup has no attempt and
    /// no lease.
    /// </summary>
    /// <param name="runId">The run the lookup is part of.</param>
    /// <param name="lookup">The lookup. Its attempt and the end of its lease are replaced when it is claimed.</param>
    public void Hold(Guid runId, ClaimedLookup lookup)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        _lookups.Add((runId, lookup));
        _lookupAttempts[(runId, lookup.RequestId)] = new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, ResultSha256: null);
    }



    /// <summary>
    /// Adds a flight set of a run that waits to be claimed. The flight sets of a run are handed out
    /// in the order they were added, each one once. Until it is claimed the flight set has no
    /// attempt and no lease.
    /// </summary>
    /// <param name="runId">The run the flight set is part of.</param>
    /// <param name="flightSet">The flight set. Its attempt and the end of its lease are replaced when it is claimed.</param>
    public void Hold(Guid runId, ClaimedFlightSet flightSet)
    {
        ArgumentNullException.ThrowIfNull(flightSet);

        _flightSets.Add((runId, flightSet));
        _flightSetAttempts[(runId, flightSet.FlightSetId)] = new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, ResultSha256: null);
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



    /// <summary>
    /// Says where the work of a run stands. The run does not have to be held: a run that is not
    /// known can still be asked for its work, as in the real store.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="work">Its work.</param>
    public void SetWork(Guid runId, RunWork work)
    {
        ArgumentNullException.ThrowIfNull(work);

        _work[runId] = work;
    }



    /// <summary>
    /// Says what a room lookup of a run says about its attempt, as if a worker had claimed it. A
    /// lookup the store was not told about, by this or by <see cref="Hold(Guid, ClaimedLookup)"/>,
    /// does not exist.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="requestId">The room lookup.</param>
    /// <param name="attempt">What it says.</param>
    public void SetLookupAttempt
    (
        Guid runId,
        Guid requestId,
        WorkAttempt attempt
    )
    {
        ArgumentNullException.ThrowIfNull(attempt);

        _lookupAttempts[(runId, requestId)] = attempt;
    }



    /// <summary>
    /// Says what a flight set of a run says about its attempt, as if a worker had claimed it. A
    /// flight set the store was not told about, by this or by
    /// <see cref="Hold(Guid, ClaimedFlightSet)"/>, does not exist.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="flightSetId">The flight set.</param>
    /// <param name="attempt">What it says.</param>
    public void SetFlightSetAttempt
    (
        Guid runId,
        Guid flightSetId,
        WorkAttempt attempt
    )
    {
        ArgumentNullException.ThrowIfNull(attempt);

        _flightSetAttempts[(runId, flightSetId)] = attempt;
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
    /// <remarks>
    /// The new run becomes the last run, in progress and holding no lease. Its work reads back as
    /// the real store would give it: the searches it covers and skips, and every planned lookup and
    /// flight set waiting. The earlier run it names, when it was in progress, is ended as its
    /// closure says, as <see cref="CloseAsync"/> ends a run, and the closure joins
    /// <see cref="Closures"/>; a finished one stays as it is.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The closure of the earlier run is missing while that run is in progress, or it names another run.
    /// </exception>
    /// <exception cref="InvalidOperationException">The earlier run to close is not known.</exception>
    /// <exception cref="KeyNotFoundException">
    /// The closure has no outcome for a search the earlier run covers or skips.
    /// </exception>
    public Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        if (CreateFailure is { } failure)
        {
            throw failure;
        }

        if (run.EarlierRunClosure is { } named && named.RunId != run.EarlierRunToClose)
        {
            throw new ArgumentException($"The closure names the run {named.RunId}, not the earlier run to close.", nameof(run));
        }

        if (run.EarlierRunToClose is { } earlierId && Known(earlierId).Status == RunStatus.InProgress)
        {
            var closure = run.EarlierRunClosure
                ?? throw new ArgumentException($"The run {earlierId} is in progress and needs a closure.", nameof(run));

            End(closure);
        }

        var id = Guid.NewGuid();

        _created.Add(run);
        _work[id] = WorkOf(run);
        Hold(new RunState(id, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        return Task.FromResult(id);
    }



    /// <inheritdoc />
    public Task<RunStatus?> ReadStatusAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        RunStatus? status = _runs.TryGetValue(runId, out var run) ? run.Status : null;

        return Task.FromResult(status);
    }



    /// <inheritdoc />
    /// <remarks>
    /// Only a lookup of the run the claim names is handed out. The lookup then says the new attempt
    /// and the lease, which <see cref="ReadLookupAttemptAsync"/> reports.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run is not known.</exception>
    public Task<ClaimedLookup?> ClaimLookupAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        Known(claim.RunId);
        _claims.Add(claim);

        var index = _lookups.FindIndex(held => held.RunId == claim.RunId);
        if (index < 0)
        {
            return Task.FromResult<ClaimedLookup?>(null);
        }

        var claimed = _lookups[index].Lookup with { Attempt = Guid.NewGuid(), LeaseExpiresUtc = claim.LeaseExpiresUtc };

        _lookups.RemoveAt(index);
        _lookupAttempts[(claim.RunId, claimed.RequestId)] = new WorkAttempt(claimed.Attempt, claim.LeaseExpiresUtc, ResultSha256: null);

        return Task.FromResult<ClaimedLookup?>(claimed);
    }



    /// <inheritdoc />
    /// <remarks>What <see cref="SetWork"/> said of this run, or what the run was created with; no work for any other run.</remarks>
    public Task<RunWork> ReadWorkAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_work.GetValueOrDefault(runId, NoWork));
    }



    /// <inheritdoc />
    /// <remarks>
    /// The run takes the status of the ending and every lease in it is given back. Nothing is
    /// written when the ending is refused.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run is not known.</exception>
    /// <exception cref="KeyNotFoundException">
    /// The ending has no outcome for a search the run covers or skips, as the real store needs one
    /// for every search of the run.
    /// </exception>
    public Task CloseAsync(RunClosure closure, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(closure);
        cancellationToken.ThrowIfCancellationRequested();

        Known(closure.RunId);
        End(closure);

        return Task.CompletedTask;
    }



    /// <summary>
    /// Ends a run as the closure says and gives every lease in it back. Nothing is written when the
    /// closure lacks the outcome of a search of the run.
    /// </summary>
    /// <exception cref="KeyNotFoundException">The closure has no outcome for a search the run covers or skips.</exception>
    private void End(RunClosure closure)
    {
        var work = _work.GetValueOrDefault(closure.RunId, NoWork);
        var missing = work
            .CoveredSearchIds
            .Concat(work.SkippedSearchIds)
            .Where(searchId => !closure.Outcomes.ContainsKey(searchId))
            .ToList();
        if (missing.Count > 0)
        {
            throw new KeyNotFoundException($"The ending of the run {closure.RunId} has no outcome for the search {missing[0]}.");
        }

        _closures.Add(closure);
        _runs[closure.RunId] = new RunState(closure.RunId, closure.Status, LatestLeaseExpiresUtc: null, LastClaimUtc: null);
        ReleaseLeasesOf(closure.RunId);
    }



    /// <inheritdoc />
    /// <remarks>The run is in progress again and every lease in it is given back.</remarks>
    /// <exception cref="InvalidOperationException">The run is not known.</exception>
    public Task ReopenAsync
    (
        Guid runId,
        DateTimeOffset resumedUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        Known(runId);

        _reopened.Add((runId, resumedUtc));
        _runs[runId] = new RunState(runId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null);
        ReleaseLeasesOf(runId);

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

        return Task.FromResult(_lookupAttempts.GetValueOrDefault((runId, requestId)));
    }



    /// <inheritdoc />
    /// <remarks>The lookup then says the hash of the result and holds no lease.</remarks>
    /// <exception cref="InvalidOperationException">The run has no such room lookup.</exception>
    public Task<bool> StoreRoomsAsync(RoomsToStore rooms, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        cancellationToken.ThrowIfCancellationRequested();
        Overtake();

        if (!_lookupAttempts.TryGetValue((rooms.RunId, rooms.RequestId), out var attempt))
        {
            throw new InvalidOperationException($"The run {rooms.RunId} has no room lookup {rooms.RequestId}.");
        }

        if (attempt.Attempt != rooms.Attempt || attempt.ResultSha256 is not null)
        {
            return Task.FromResult(false);
        }

        _storedRooms.Add(rooms);
        _lookupAttempts[(rooms.RunId, rooms.RequestId)] = new WorkAttempt(attempt.Attempt, LeaseExpiresUtc: null, rooms.ResultSha256);

        return Task.FromResult(true);
    }



    /// <summary>
    /// Runs once, when the next result is being stored and before the store looks at the work: what
    /// another call stores between a caller's read of an attempt and its write.
    /// </summary>
    public Action? BeforeNextStore { get; set; }



    private void Overtake()
    {
        var overtaking = BeforeNextStore;
        BeforeNextStore = null;
        overtaking?.Invoke();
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

        return Task.FromResult(_flightSetAttempts.GetValueOrDefault((runId, flightSetId)));
    }



    /// <inheritdoc />
    /// <remarks>The flight set then says the hash of the result and holds no lease.</remarks>
    /// <exception cref="InvalidOperationException">The run has no such flight set.</exception>
    public Task<bool> StoreFlightsAsync(FlightsToStore flights, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flights);
        cancellationToken.ThrowIfCancellationRequested();
        Overtake();

        if (!_flightSetAttempts.TryGetValue((flights.RunId, flights.FlightSetId), out var attempt))
        {
            throw new InvalidOperationException($"The run {flights.RunId} has no flight set {flights.FlightSetId}.");
        }

        if (attempt.Attempt != flights.Attempt || attempt.ResultSha256 is not null)
        {
            return Task.FromResult(false);
        }

        _storedFlights.Add(flights);
        _flightSetAttempts[(flights.RunId, flights.FlightSetId)] = new WorkAttempt(attempt.Attempt, LeaseExpiresUtc: null, flights.ResultSha256);

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    /// <remarks>
    /// Only a flight set of the run the claim names is handed out. The flight set then says the new
    /// attempt and the lease, which <see cref="ReadFlightSetAttemptAsync"/> reports.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The run is not known.</exception>
    public Task<ClaimedFlightSet?> ClaimFlightSetAsync(WorkClaim claim, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(claim);
        cancellationToken.ThrowIfCancellationRequested();

        Known(claim.RunId);
        _claims.Add(claim);

        var index = _flightSets.FindIndex(held => held.RunId == claim.RunId);
        if (index < 0)
        {
            return Task.FromResult<ClaimedFlightSet?>(null);
        }

        var claimed = _flightSets[index].FlightSet with { Attempt = Guid.NewGuid(), LeaseExpiresUtc = claim.LeaseExpiresUtc };

        _flightSets.RemoveAt(index);
        _flightSetAttempts[(claim.RunId, claimed.FlightSetId)] = new WorkAttempt(claimed.Attempt, claim.LeaseExpiresUtc, ResultSha256: null);

        return Task.FromResult<ClaimedFlightSet?>(claimed);
    }



    private RunState Known(Guid runId)
    {
        return _runs.GetValueOrDefault(runId)
            ?? throw new InvalidOperationException($"The run {runId} is not known to the store.");
    }



    /// <summary>
    /// Gives back every lease held in a run: its lookups and flight sets keep their attempt and
    /// their result, and say no lease.
    /// </summary>
    private void ReleaseLeasesOf(Guid runId)
    {
        foreach (var key in _lookupAttempts.Keys.Where(key => key.RunId == runId).ToList())
        {
            _lookupAttempts[key] = _lookupAttempts[key] with { LeaseExpiresUtc = null };
        }

        foreach (var key in _flightSetAttempts.Keys.Where(key => key.RunId == runId).ToList())
        {
            _flightSetAttempts[key] = _flightSetAttempts[key] with { LeaseExpiresUtc = null };
        }
    }



    /// <summary>
    /// The work of a run that was just created, as the real store reads it back: the searches by
    /// id, and one waiting piece of work for each planned lookup and flight set and for each search
    /// that wants it.
    /// </summary>
    private static RunWork WorkOf(NewRun run)
    {
        var wanted = run
            .Expansion
            .Items
            .SelectMany(item => Enumerable.Repeat(new SearchWork(item.SearchId, WorkStatus.Pending), 1 + item.FlightSets.Count))
            .ToList();

        return new RunWork
        (
            SearchIdsOf(run, isSkipped: false),
            SearchIdsOf(run, isSkipped: true),
            [.. Enumerable.Repeat(WorkStatus.Pending, run.Expansion.Requests.Count + run.Expansion.FlightSets.Count)],
            wanted
        );
    }



    private static List<Guid> SearchIdsOf(NewRun run, bool isSkipped)
    {
        return run
            .Searches
            .Where(search => search.SkipReason is not null == isSkipped)
            .Select(search => search.SearchId)
            .Order()
            .ToList();
    }
}
