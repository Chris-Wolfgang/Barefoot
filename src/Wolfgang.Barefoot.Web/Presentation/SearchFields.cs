using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Validation;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// The fields of the search editor, named as <see cref="SearchDefinition"/> names them: what a person
/// calls each, and which one an answer of the API is about.
/// </summary>
internal static class SearchFields
{
    /// <summary>
    /// The field of each code that can be about only one. The API's answer carries a code and no field, so
    /// a code that can be about several is shown over the form instead.
    /// </summary>
    private static readonly Dictionary<string, string> FieldByCode = new(StringComparer.Ordinal)
    {
        [SearchErrors.NameRequired.Name] = nameof(SearchDefinition.Name),
        [SearchErrors.NameTooLong.Name] = nameof(SearchDefinition.Name),
        [SearchStateErrors.NameTaken.Name] = nameof(SearchDefinition.Name),
        [SearchErrors.BrandUnknown.Name] = nameof(SearchDefinition.Brand),
        [SearchErrors.WindowKindUnknown.Name] = nameof(SearchDefinition.WindowKind),
        [SearchErrors.WindowDatesReversed.Name] = nameof(SearchDefinition.LastCheckIn),
        [SearchErrors.WindowTooLong.Name] = nameof(SearchDefinition.LastCheckIn),
        [SearchErrors.WindowTooFarAhead.Name] = nameof(SearchDefinition.LastCheckIn),
        [SearchErrors.NightsNotPositive.Name] = nameof(SearchDefinition.NightCount),
        [SearchErrors.NightsTooMany.Name] = nameof(SearchDefinition.NightCount),
        [SearchErrors.AdultsNotPositive.Name] = nameof(SearchDefinition.AdultCount),
        [SearchErrors.ResortsRequired.Name] = nameof(SearchDefinition.ResortIds),
        [SearchErrors.CabinRequired.Name] = nameof(SearchDefinition.Cabin),
        [SearchErrors.CabinUnknown.Name] = nameof(SearchDefinition.Cabin),
        [SearchErrors.AirportsRequired.Name] = nameof(SearchDefinition.DepartureAirportIds),
    };



    /// <summary>The field an answer of the API is about, or <see langword="null"/> when its code does not tell.</summary>
    /// <param name="code">The code of the answer's problem.</param>
    public static string? Of(string? code)
    {
        return code is null
            ? null
            : FieldByCode.GetValueOrDefault(code);
    }



    /// <summary>
    /// What is missing, in a person's words and each once: "brand, check-in window, resorts".
    /// </summary>
    /// <param name="leftOut">What <see cref="SearchDraft.LeftOut"/> reported.</param>
    public static string Named(IEnumerable<ValidationFailure> leftOut)
    {
        return string.Join
        (
            ", ",
            leftOut
                .Select(failure => NameOf(failure.Code))
                .Distinct(StringComparer.Ordinal)
        );
    }



    private static string NameOf(ErrorCode code)
    {
        return Of(code.Name) switch
        {
            nameof(SearchDefinition.Brand) => "brand",
            nameof(SearchDefinition.NightCount) => "nights",
            nameof(SearchDefinition.AdultCount) => "adults",
            nameof(SearchDefinition.ResortIds) => "resorts",
            nameof(SearchDefinition.Cabin) => "cabin",
            nameof(SearchDefinition.DepartureAirportIds) => "departure airports",
            _ => "check-in window",
        };
    }
}
