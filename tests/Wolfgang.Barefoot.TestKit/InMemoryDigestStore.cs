using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Stored digests held in memory, for tests of the service that completes a search. Like the real
/// store, it keeps the first digest of a search in a run and stores no second one.
/// </summary>
public sealed class InMemoryDigestStore : IDigestStore
{
    private readonly Dictionary<(Guid RunId, Guid SearchId), SearchRunStage> _stages = [];

    private readonly List<DigestToStore> _stored = [];

    private readonly Dictionary<(Guid RunId, Guid SearchId), PartTotals> _totals = [];



    /// <summary>The digests that were stored, in the order stored.</summary>
    public IReadOnlyList<DigestToStore> Stored => _stored;



    /// <summary>
    /// The totals stored for a search's part of a run, or <see langword="null"/> when none were.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    public PartTotals? TotalsOf(Guid runId, Guid searchId)
    {
        return _totals.GetValueOrDefault((runId, searchId));
    }



    /// <summary>
    /// Makes a search part of a run, at a stage.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="stage">How far the search has come within the run.</param>
    public void Hold(Guid runId, Guid searchId, SearchRunStage stage)
    {
        _stages[(runId, searchId)] = stage;
    }



    /// <inheritdoc />
    public Task<SearchRunStage?> ReadStageAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        SearchRunStage? found = _stages.TryGetValue((runId, searchId), out var stage) ? stage : null;

        return Task.FromResult(found);
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The search is not part of the run.</exception>
    public Task<bool> StoreAsync(DigestToStore digest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(digest);
        cancellationToken.ThrowIfCancellationRequested();

        var key = (digest.RunId, digest.SearchId);

        if (!_stages.TryGetValue(key, out var stage))
        {
            throw new InvalidOperationException($"The search {digest.SearchId} is not part of the run {digest.RunId}.");
        }

        if (stage >= SearchRunStage.Aggregated)
        {
            return Task.FromResult(false);
        }

        _stages[key] = SearchRunStage.Aggregated;
        _stored.Add(digest);

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    /// <remarks>A search is part of a run once it was held there (<see cref="Hold"/>).</remarks>
    public Task<bool> StoreTotalsAsync
    (
        Guid runId,
        Guid searchId,
        PartTotals totals,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(totals);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_stages.ContainsKey((runId, searchId)))
        {
            return Task.FromResult(false);
        }

        _totals[(runId, searchId)] = totals;

        return Task.FromResult(true);
    }
}
