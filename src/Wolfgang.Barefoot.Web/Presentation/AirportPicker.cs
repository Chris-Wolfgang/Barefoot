using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// Finds departure airports by what a person types, in the list that is already loaded: a query for each
/// key would keep the database awake (ADR 0001).
/// </summary>
internal static class AirportPicker
{
    /// <summary>The most airports offered for one text; a person who gets this many types more.</summary>
    public const int MaxMatchCount = 8;



    /// <summary>
    /// The airports a text can mean, by code: the one with that code, or those whose code, name or city
    /// holds it. Only airports the site offers to fly from, and none that is chosen already.
    /// </summary>
    /// <param name="airports">Every airport.</param>
    /// <param name="text">What was typed.</param>
    /// <param name="chosen">The airports chosen already.</param>
    /// <returns>At most <see cref="MaxMatchCount"/>; empty for a blank text.</returns>
    public static IReadOnlyList<AirportResponse> Find(IEnumerable<AirportResponse> airports, string? text, IReadOnlyCollection<Guid> chosen)
    {
        var find = text?.Trim();

        if (string.IsNullOrEmpty(find))
        {
            return [];
        }

        var matches = airports
            .Where(airport => airport.IsDeparture && !chosen.Contains(airport.Id) && Mentions(airport, find))
            .OrderBy(airport => airport.Code, StringComparer.Ordinal)
            .ToList();

        return matches.Find(airport => string.Equals(airport.Code, find, StringComparison.OrdinalIgnoreCase)) is { } exact
            ? [exact]
            : matches
                .Take(MaxMatchCount)
                .ToList();
    }



    /// <summary>
    /// The airports offered as a person types, before anything is asked of the server: every airport the site
    /// offers to fly from, by code. The browser filters them by code and by the text shown with each.
    /// </summary>
    /// <param name="airports">Every airport.</param>
    /// <returns>The departure airports, by code.</returns>
    public static IReadOnlyList<AirportResponse> Offered(IEnumerable<AirportResponse> airports)
    {
        return airports
            .Where(airport => airport.IsDeparture)
            .OrderBy(airport => airport.Code, StringComparer.Ordinal)
            .ToList();
    }



    private static bool Mentions(AirportResponse airport, string find)
    {
        return Holds(airport.Code, find)
            || Holds(airport.Name, find)
            || Holds(airport.City, find);
    }



    private static bool Holds(string value, string find)
    {
        return value.Contains(find, StringComparison.OrdinalIgnoreCase);
    }
}
