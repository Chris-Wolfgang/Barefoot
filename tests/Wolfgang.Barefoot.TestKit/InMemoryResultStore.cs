using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The runs of searches, held in memory, for tests of the service that reads results. It answers
/// with exactly what a test gave it, and sees a search only as the visibility it is given allows.
/// </summary>
public sealed class InMemoryResultStore : IResultStore
{
    private readonly Dictionary<Guid, Guid> _owners = [];

    private readonly List<HeldRun> _runs = [];

    private readonly List<HeldFlightSet> _flightSets = [];



    /// <summary>
    /// Makes a search known, with its owner.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="ownerId">Its owner.</param>
    public void HoldSearch(Guid searchId, Guid ownerId)
    {
        _owners[searchId] = ownerId;
    }



    /// <summary>
    /// Makes a search part of a run. The search must be held first.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="runId">The run.</param>
    /// <param name="run">The search's part of the run, as the run picker shows it.</param>
    public void HoldRun(Guid searchId, Guid runId, ResultRunResponse run)
    {
        ArgumentNullException.ThrowIfNull(run);

        _runs.Add(new HeldRun(searchId, runId, run));
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<ResultRunResponse>?> ReadRunsAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ResultRunResponse>? runs = IsSeen(searchId, visibility)
            ? _runs
                .Where(held => held.SearchId == searchId)
                .Select(held => held.Run)
                .ToList()
            : null;

        return Task.FromResult(runs);
    }



    /// <inheritdoc />
    public Task<SearchRunKey?> FindSearchRunAsync
    (
        Guid searchRunId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var found = _runs.Find(held => held.Run.SearchRunId == searchRunId && IsSeen(held.SearchId, visibility));

        SearchRunKey? key = found is null ? null : new SearchRunKey(found.RunId, found.SearchId);

        return Task.FromResult(key);
    }



    /// <summary>
    /// Makes a flight set known, with the search that wanted it and its round trips. A set wanted by
    /// several searches is held once for each.
    /// </summary>
    /// <param name="flightSetId">The flight set.</param>
    /// <param name="searchId">A search that wanted it. The search must be held first.</param>
    /// <param name="options">Its round trips.</param>
    public void HoldFlightSet(Guid flightSetId, Guid searchId, IReadOnlyList<StoredFlightOption> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _flightSets.Add(new HeldFlightSet(flightSetId, searchId, options));
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<StoredFlightOption>?> ReadFlightOptionsAsync
    (
        Guid flightSetId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var found = _flightSets.Find(held => held.FlightSetId == flightSetId && IsSeen(held.SearchId, visibility));

        return Task.FromResult(found?.Options);
    }



    private bool IsSeen(Guid searchId, Visibility visibility)
    {
        return _owners.TryGetValue(searchId, out var ownerId) && visibility.Sees(ownerId);
    }



    private sealed record HeldRun(Guid SearchId, Guid RunId, ResultRunResponse Run);



    private sealed record HeldFlightSet(Guid FlightSetId, Guid SearchId, IReadOnlyList<StoredFlightOption> Options);
}
