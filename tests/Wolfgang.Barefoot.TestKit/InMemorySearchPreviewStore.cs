using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The resorts a search preview reads, held in memory. Like the real store it gives only the
/// resorts asked for that exist.
/// </summary>
public sealed class InMemorySearchPreviewStore : ISearchPreviewStore
{
    private readonly List<PreviewResort> _resorts = [];



    /// <summary>Adds a resort.</summary>
    /// <param name="resort">The resort.</param>
    public void Hold(PreviewResort resort)
    {
        _resorts.Add(resort);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<PreviewResort>> ReadResortsAsync
    (
        IReadOnlyList<Guid> resortIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(resortIds);
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<PreviewResort> found = _resorts
            .Where(resort => resortIds.Contains(resort.ResortId))
            .ToList();

        return Task.FromResult(found);
    }
}
