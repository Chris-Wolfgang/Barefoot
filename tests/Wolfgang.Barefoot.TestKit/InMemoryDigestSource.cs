using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// What runs found for searches, held in memory, for tests of the service that builds a digest.
/// It answers with exactly what a test gave it and works nothing out: which run is the previous
/// one, for example, is what the test says it is.
/// </summary>
public sealed class InMemoryDigestSource : IDigestSource
{
    private static readonly DigestProgress NoProgress = new(0, 0, 0, 0);

    private readonly Dictionary<(Guid RunId, Guid SearchId), DigestSearch> _searches = [];

    private readonly Dictionary<(Guid RunId, Guid SearchId), IReadOnlyList<FoundRoom>> _rooms = [];

    private readonly Dictionary<(Guid RunId, Guid SearchId), IReadOnlyList<FoundFare>> _fares = [];

    private readonly Dictionary<(Guid RunId, Guid SearchId), DigestProgress> _progress = [];

    private readonly Dictionary<(Guid RunId, Guid SearchId), Guid> _previousRuns = [];



    /// <summary>
    /// Makes a search part of a run, as the run took it.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="search">The search.</param>
    public void Hold(Guid runId, DigestSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);

        _searches[(runId, search.SearchId)] = search;
    }



    /// <summary>
    /// Sets what the run found for the search.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="rooms">The rooms found.</param>
    /// <param name="fares">The round trips found; none by default.</param>
    public void HoldFound
    (
        Guid runId,
        Guid searchId,
        IReadOnlyList<FoundRoom> rooms,
        IReadOnlyList<FoundFare>? fares = null
    )
    {
        ArgumentNullException.ThrowIfNull(rooms);

        _rooms[(runId, searchId)] = rooms;
        _fares[(runId, searchId)] = fares ?? [];
    }



    /// <summary>
    /// Sets how many of the search's lookups are done in the run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="progress">The counts.</param>
    public void HoldProgress(Guid runId, Guid searchId, DigestProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);

        _progress[(runId, searchId)] = progress;
    }



    /// <summary>
    /// Names the run the search's digest in a run compares its prices with.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="previousRunId">The run before.</param>
    public void HoldPreviousRun(Guid runId, Guid searchId, Guid previousRunId)
    {
        _previousRuns[(runId, searchId)] = previousRunId;
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<FoundRoom>> ReadRoomsAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_rooms.GetValueOrDefault((runId, searchId), []));
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<FoundFare>> ReadFaresAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_fares.GetValueOrDefault((runId, searchId), []));
    }



    /// <inheritdoc />
    public Task<DigestSearch?> ReadSearchAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_searches.GetValueOrDefault((runId, searchId)));
    }



    /// <inheritdoc />
    public Task<Guid?> ReadPreviousRunAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        Guid? previous = _previousRuns.TryGetValue((runId, searchId), out var found) ? found : null;

        return Task.FromResult(previous);
    }



    /// <inheritdoc />
    public Task<DigestProgress> ReadProgressAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_progress.GetValueOrDefault((runId, searchId), NoProgress));
    }
}
