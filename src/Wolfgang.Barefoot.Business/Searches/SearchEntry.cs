using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// What a search definition must look like before it is stored (DESIGN §4; Barefoot#65, #67): a
/// Draft may leave out what it does not know yet, and a search that runs, or has run, must be
/// complete. Without flights, the values that matter only for flights are dropped, never refused.
/// </summary>
/// <remarks>
/// <para>
/// Left out means one of: no brand, no resort, no nights, no adults, no kind of check-in window or
/// a part of one missing, and, with flights, no cabin or no departure airport. A value that is
/// given and wrong is refused in every status. A name is needed in every status: it is how the
/// owner tells the search from the others.
/// </para>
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
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ErrorCodeException">
    /// The first rule of <see cref="SearchErrors"/> the definition breaks: in a Draft, only a value
    /// that is wrong; otherwise also one that is left out.
    /// </exception>
    public static SearchDefinition Of(SearchDefinition definition, SearchStatus status)
    {
        var stored = FlightFields.DropUnused(definition);
        var refused = SearchValidator
            .Validate(stored)
            .FirstOrDefault(failure => status != SearchStatus.Draft || !IsLeftOut(failure, stored));

        if (refused is not null)
        {
            throw ErrorCodeException.Of(refused);
        }

        return stored with { Name = stored.Name.Trim() };
    }



    /// <summary>
    /// Refuses a definition that leaves out something a search needs to run.
    /// </summary>
    /// <param name="definition">The definition as stored.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    /// <exception cref="ErrorCodeException">The first rule of <see cref="SearchErrors"/> the definition breaks.</exception>
    public static void RequireComplete(SearchDefinition definition)
    {
        Of(definition, SearchStatus.Active);
    }



    /// <summary>
    /// Whether a broken rule says only that something was left out, which a Draft may do.
    /// </summary>
    private static bool IsLeftOut(ValidationFailure failure, SearchDefinition definition)
    {
        var code = failure.Code;

        return code == SearchErrors.ResortsRequired
            || code == SearchErrors.WindowIncomplete
            || code == SearchErrors.AirportsRequired
            || code == SearchErrors.CabinRequired
            || (code == SearchErrors.BrandUnknown && definition.Brand == Brand.NotSet)
            || (code == SearchErrors.WindowKindUnknown && definition.WindowKind == WindowKind.NotSet)
            || (code == SearchErrors.NightsNotPositive && definition.NightCount == 0)
            || (code == SearchErrors.AdultsNotPositive && definition.AdultCount == 0);
    }
}
