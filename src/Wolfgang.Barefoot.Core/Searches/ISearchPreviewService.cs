using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// What a search would cost a run, worked out before it is saved (Barefoot#69; #66).
/// </summary>
public interface ISearchPreviewService
{
    /// <summary>
    /// What <paramref name="definition"/> resolves to today and adds to a run. Nothing is stored.
    /// </summary>
    /// <param name="definition">The definition as the editor has it; a Draft may leave things out.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<SearchPreviewResponse> PreviewAsync(SearchDefinition definition, CancellationToken cancellationToken);
}
