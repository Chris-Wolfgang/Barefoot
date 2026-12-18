using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The room vocabularies as they were discovered (DESIGN §7; Barefoot#93), and what is needed to
/// tell which of their values have gone stale.
/// </summary>
public interface IVocabularyStore
{
    /// <summary>
    /// The values of one vocabulary, or of all four, in the order of the vocabulary and then of
    /// the value. Stale ones are included: a value is never deleted.
    /// </summary>
    /// <param name="kind">Only values of this vocabulary, or <see langword="null"/> for all four.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<SeenVocabularyValue>> ReadValuesAsync(VocabularyKind? kind, CancellationToken cancellationToken);



    /// <summary>
    /// One page of the values of one vocabulary, or of all four, stale ones included, by keyset
    /// (ADR 0012 §5): ordered by the value's text and then by its id, since two vocabularies may
    /// each have the same text.
    /// </summary>
    /// <param name="kind">Only values of this vocabulary, or <see langword="null"/> for all four.</param>
    /// <param name="find">
    /// Text a value must contain, whatever its case, or <see langword="null"/> to list them all.
    /// </param>
    /// <param name="query">Which page, ordered by one of <see cref="ReferenceLists.VocabularyFields"/>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<SeenVocabularyValue>> ListValuesAsync
    (
        VocabularyKind? kind,
        string? find,
        PageQuery query,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// When each run that read results started, in any order. A run that failed outright read
    /// none and is left out.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<DateTimeOffset>> ReadRunStartsAsync(CancellationToken cancellationToken);
}
