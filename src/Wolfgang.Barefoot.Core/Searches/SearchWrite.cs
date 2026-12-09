using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The answer of a write to a stored search (<see cref="ISearchStore"/>): what became of it and,
/// once stored, the search as it is now.
/// </summary>
/// <param name="Outcome">What became of the write.</param>
/// <param name="Search">The search as stored, when <paramref name="Outcome"/> is <see cref="SearchWriteOutcome.Stored"/>.</param>
/// <param name="Field">
/// When a choice is unknown, the field of the definition that names it, as the definition names
/// the field.
/// </param>
/// <param name="ChoiceId">When a choice is unknown, the id it gave.</param>
public sealed record SearchWrite
(
    SearchWriteOutcome Outcome,
    SearchResponse? Search = null,
    string? Field = null,
    Guid? ChoiceId = null
)
{
    /// <summary>
    /// The answer of a write that was stored.
    /// </summary>
    /// <param name="search">The search as stored.</param>
    public static SearchWrite Stored(SearchResponse search)
    {
        return new SearchWrite(SearchWriteOutcome.Stored, search);
    }



    /// <summary>
    /// The answer of a write refused because the definition names something the search cannot name.
    /// </summary>
    /// <param name="field">The field of the definition, as the definition names it.</param>
    /// <param name="choiceId">The id the field gave.</param>
    public static SearchWrite ChoiceUnknown(string field, Guid choiceId)
    {
        return new SearchWrite(SearchWriteOutcome.ChoiceUnknown, Field: field, ChoiceId: choiceId);
    }
}
