using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// What a search may leave out while it is a Draft (DESIGN §4; Barefoot#65). The API refuses by these
/// rules and the editor shows them before it asks.
/// </summary>
/// <remarks>
/// Left out means one of: no brand, no resort, no nights, no adults, no kind of check-in window or
/// a part of one missing, and, with flights, no cabin or no departure airport. A value that is
/// given and wrong is refused in every status. A name is needed in every status: it is how the
/// owner tells the search from the others.
/// </remarks>
public static class SearchCompleteness
{
    /// <summary>
    /// The broken rules that keep a definition from being stored for a search in <paramref name="status"/>:
    /// for a Draft only the values that are wrong, otherwise also those left out.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <param name="status">The status of the search it is for: a new search is a Draft.</param>
    /// <param name="today">Today's date, as the caller's clock gives it in UTC (<see cref="SearchValidator.Validate"/>).</param>
    /// <returns>The failures, in the order <see cref="SearchValidator"/> reports them; empty when it can be stored.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<ValidationFailure> RefusalsOf(SearchDefinition definition, SearchStatus status, DateOnly today)
    {
        return SearchValidator
            .Validate(definition, today)
            .Where(failure => status != SearchStatus.Draft || !IsLeftOut(failure, definition))
            .ToList();
    }



    /// <summary>
    /// What a definition leaves out that a search needs to run.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <returns>The failures, in the order <see cref="SearchValidator"/> reports them; empty when nothing is left out.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<ValidationFailure> LeftOutOf(SearchDefinition definition)
    {
        return SearchValidator
            .ValidateUndated(definition)
            .Where(failure => IsLeftOut(failure, definition))
            .ToList();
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
