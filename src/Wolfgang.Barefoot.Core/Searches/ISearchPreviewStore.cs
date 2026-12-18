namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// Reads what a search preview needs from the database (Barefoot#69).
/// </summary>
public interface ISearchPreviewStore
{
    /// <summary>
    /// The resorts among <paramref name="resortIds"/> that exist. A resort is online when its open
    /// span says so, as a run reads it.
    /// </summary>
    /// <param name="resortIds">The resorts a definition names.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<PreviewResort>> ReadResortsAsync
    (
        IReadOnlyList<Guid> resortIds,
        CancellationToken cancellationToken
    );
}
