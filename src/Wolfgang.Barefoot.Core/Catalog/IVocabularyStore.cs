using Wolfgang.Barefoot.Contracts.Catalog;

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
    /// When each run that read results started, in any order. A run that failed outright read
    /// none and is left out.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<DateTimeOffset>> ReadRunStartsAsync(CancellationToken cancellationToken);
}
