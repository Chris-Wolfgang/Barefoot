using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="InMemoryRunNoticeStore"/> that counts the calls made to it, for tests that a run's
/// notices ask the store only for what they need.
/// </summary>
public sealed class CountingRunNoticeStore : IRunNoticeStore
{
    /// <summary>The store the calls go to, to make searches and resorts known.</summary>
    public InMemoryRunNoticeStore Inner { get; } = new();



    /// <summary>How many times the facts were read.</summary>
    public int FactReads { get; private set; }



    /// <summary>How many times searches were deactivated.</summary>
    public int Deactivations { get; private set; }



    /// <inheritdoc />
    public Task<RunNoticeFacts> ReadFactsAsync
    (
        IReadOnlyCollection<Guid> searchIds,
        IReadOnlyCollection<Guid> resortIds,
        CancellationToken cancellationToken
    )
    {
        FactReads++;

        return Inner.ReadFactsAsync(searchIds, resortIds, cancellationToken);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> ReadResortsBackOnlineAsync(CancellationToken cancellationToken)
    {
        return Inner.ReadResortsBackOnlineAsync(cancellationToken);
    }



    /// <inheritdoc />
    public Task<int> DeactivateAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken)
    {
        Deactivations++;

        return Inner.DeactivateAsync(searchIds, cancellationToken);
    }
}
