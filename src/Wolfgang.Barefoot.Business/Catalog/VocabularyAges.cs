using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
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
            .Select(value => ResponseOf(value, runStarts, staleAfter))
            .ToList();
    }



    /// <summary>
    /// One page of the values of one vocabulary, or of all four, each with its age, ordered by the
    /// value's text. The number of searches that use a value is not told here.
    /// </summary>
    /// <param name="kind">Only values of this vocabulary, or <see langword="null"/> for all four.</param>
    /// <param name="find">Text a value must contain, whatever its case, or <see langword="null"/> to list them all.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PageErrors.Malformed"/>: the page asked for is not valid, or its cursor is from the
    /// list of another vocabulary or of other text.
    /// </exception>
    public async Task<Page<VocabularyValueResponse>> ListAsync
    (
        VocabularyKind? kind,
        string? find,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(page);

        if (!PageQuery.TryResolve(page, ReferenceLists.VocabularyFields, ReferenceLists.ByValue, PageFilter.Of(kind?.ToString(), find), out var query))
        {
            throw new ErrorCodeException(PageErrors.Malformed);
        }

        var staleAfter = await _settings
            .GetAsync(VocabularySettings.StaleAfterRuns, cancellationToken)
            .ConfigureAwait(false);
        var values = await _store
            .ListValuesAsync(kind, find, query, cancellationToken)
            .ConfigureAwait(false);
        var runStarts = await _store
            .ReadRunStartsAsync(cancellationToken)
            .ConfigureAwait(false);

        return new Page<VocabularyValueResponse>
        (
            values
                .Items
                .Select(value => ResponseOf(value, runStarts, staleAfter))
                .ToList(),
            values.NextCursor,
            values.PreviousCursor,
            values.FirstItemIndex,
            values.TotalCount
        );
    }



    /// <summary>
    /// A value as the API answers it: with its age against the runs that read results.
    /// </summary>
    private static VocabularyValueResponse ResponseOf(SeenVocabularyValue value, IReadOnlyList<DateTimeOffset> runStarts, int staleAfter)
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
}
