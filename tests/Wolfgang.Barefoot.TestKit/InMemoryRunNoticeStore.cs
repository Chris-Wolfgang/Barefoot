using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The names a run tells owners about, held in memory, for tests of the service that starts a run.
/// It records which searches it was asked to deactivate.
/// </summary>
public sealed class InMemoryRunNoticeStore : IRunNoticeStore
{
    private readonly Dictionary<Guid, SearchOwner> _searches = [];

    private readonly Dictionary<Guid, string> _resorts = [];

    private readonly List<Guid> _deactivated = [];

    private readonly List<Guid> _backOnline = [];



    /// <summary>The searches that were deactivated, in the order asked.</summary>
    public IReadOnlyList<Guid> Deactivated => _deactivated;



    /// <summary>
    /// Makes a search known.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="owner">Whose it is and what it is called.</param>
    public void Hold(Guid searchId, SearchOwner owner)
    {
        ArgumentNullException.ThrowIfNull(owner);

        _searches[searchId] = owner;
    }



    /// <summary>
    /// Makes a resort known.
    /// </summary>
    /// <param name="resortId">The resort.</param>
    /// <param name="name">What it is called.</param>
    public void HoldResort(Guid resortId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        _resorts[resortId] = name;
    }



    /// <inheritdoc />
    public Task<RunNoticeFacts> ReadFactsAsync
    (
        IReadOnlyCollection<Guid> searchIds,
        IReadOnlyCollection<Guid> resortIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(searchIds);
        ArgumentNullException.ThrowIfNull(resortIds);
        cancellationToken.ThrowIfCancellationRequested();

        var searches = _searches
            .Where(search => searchIds.Contains(search.Key))
            .ToDictionary(search => search.Key, search => search.Value);
        var resorts = _resorts
            .Where(resort => resortIds.Contains(resort.Key))
            .ToDictionary(resort => resort.Key, resort => resort.Value, EqualityComparer<Guid>.Default);

        return Task.FromResult(new RunNoticeFacts(searches, resorts));
    }



    /// <summary>
    /// Makes a resort one that is online again while an issue still says it was skipped.
    /// </summary>
    /// <param name="resortId">The resort.</param>
    public void HoldBackOnline(Guid resortId)
    {
        _backOnline.Add(resortId);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> ReadResortsBackOnlineAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<Guid> held = [.. _backOnline];

        return Task.FromResult(held);
    }



    /// <inheritdoc />
    public Task<int> DeactivateAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(searchIds);
        cancellationToken.ThrowIfCancellationRequested();

        var known = searchIds
            .Where(_searches.ContainsKey)
            .Except(_deactivated)
            .ToList();

        _deactivated.AddRange(known);

        return Task.FromResult(known.Count);
    }
}
