using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// The room vocabularies with the age of each value (DESIGN §7; Barefoot#93): how many runs have
/// read results since a result last carried it, and whether that makes it stale. A stale value is
/// greyed in the search editor and stays in the list.
/// </summary>
public sealed class VocabularyAges
{
    private readonly IVocabularyStore _store;

    private readonly ISettings _settings;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The room vocabularies.</param>
    /// <param name="settings">The settings.</param>
    public VocabularyAges(IVocabularyStore store, ISettings settings)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);

        _store = store;
        _settings = settings;
    }



    /// <summary>
    /// The values of one vocabulary, or of all four, each with its age, in the order of the
    /// vocabulary and then of the value. The number of searches that use a value is not told here.
    /// </summary>
    /// <param name="kind">Only values of this vocabulary, or <see langword="null"/> for all four.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<IReadOnlyList<VocabularyValueResponse>> ListAsync(VocabularyKind? kind, CancellationToken cancellationToken)
    {
        var staleAfter = await _settings
            .GetAsync(VocabularySettings.StaleAfterRuns, cancellationToken)
            .ConfigureAwait(false);
        var values = await _store
            .ReadValuesAsync(kind, cancellationToken)
            .ConfigureAwait(false);
        var runStarts = await _store
            .ReadRunStartsAsync(cancellationToken)
            .ConfigureAwait(false);

        return values
            .Select
            (
                value =>
                {
                    var age = VocabularyStaleness.Of(value.LastSeenUtc, runStarts, staleAfter);

                    return new VocabularyValueResponse
                    (
                        value.Id,
                        value.Kind,
                        value.Value,
                        value.LastSeenUtc,
                        age.RunsSinceSeenCount,
                        age.IsStale,
                        SearchCount: null
                    );
                }
            )
            .ToList();
    }
}
