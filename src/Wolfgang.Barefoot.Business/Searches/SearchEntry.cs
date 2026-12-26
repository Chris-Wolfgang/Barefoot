using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// What a search definition must look like before it is stored (DESIGN §4; Barefoot#65, #67): a
/// Draft may leave out what it does not know yet, and a search that runs, or has run, must be
/// complete. Without flights, the values that matter only for flights are dropped, never refused.
/// </summary>
/// <remarks>
/// <para>What may be left out is <see cref="SearchCompleteness"/>, which the editor uses too.</para>
/// <para>
/// The first broken rule is refused, in the order <see cref="SearchValidator"/> reports them;
/// the editor shows them all, as it calls the same validator.
/// </para>
/// </remarks>
public static class SearchEntry
{
    /// <summary>
    /// The definition as it is stored for a search in <paramref name="status"/>: its name trimmed
    /// and, without flights, no flight value.
    /// </summary>
    /// <param name="definition">The definition as entered.</param>
    /// <param name="status">The status of the search it is for: a new search is a Draft.</param>
    /// <param name="today">Today's date, as the caller's clock gives it in UTC: how far ahead a check-in may be is counted from it.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ErrorCodeException">
    /// The first rule of <see cref="SearchErrors"/> the definition breaks: in a Draft, only a value
    /// that is wrong; otherwise also one that is left out.
    /// </exception>
    public static SearchDefinition Of(SearchDefinition definition, SearchStatus status, DateOnly today)
    {
        var stored = FlightFields.DropUnused(definition);
        var refused = SearchCompleteness.RefusalsOf(stored, status, today);

        if (refused.Count > 0)
        {
            throw ErrorCodeException.Of(refused[0]);
        }

        return stored with { Name = stored.Name.Trim() };
    }



    /// <summary>
    /// Refuses a definition that leaves out something a search needs to run.
    /// </summary>
    /// <param name="definition">The definition as stored.</param>
    /// <param name="today">Today's date, as the caller's clock gives it in UTC.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ErrorCodeException">The first rule of <see cref="SearchErrors"/> the definition breaks.</exception>
    public static void RequireComplete(SearchDefinition definition, DateOnly today)
    {
        Of(definition, SearchStatus.Active, today);
    }
}
