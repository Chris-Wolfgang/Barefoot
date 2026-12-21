using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// Reads the airport list from the Vacation page's own page data (docs/API-NOTES.md, "Catalogs";
/// Barefoot#89). The list holds the departure airports and the resorts' gateway airports alike;
/// which is which follows from the resorts, so the API decides it.
/// </summary>
/// <remarks>
/// An airport is an object with an airport name and a three-letter airport code, and no resort code
/// (an object with a resort code is a resort's gateway, read by <see cref="ResortListReader"/>). The
/// first object for a code is the one read. An airport with no city or no country is not what the
/// page used to show, and nothing is read from that page; nor from a page with no airports.
/// </remarks>
public static class AirportListReader
{
    private const string AirportName = "airportName";

    private const string Code = "gateway";

    private const string ResortCode = "resortCode";

    private const string City = "city";

    private const string State = "state";

    private const string Country = "country";



    /// <summary>
    /// Reads the airports.
    /// </summary>
    /// <param name="page">The Vacation page's markup.</param>
    /// <param name="snapshot">The airports, in page order, when they were read.</param>
    /// <param name="error">What could not be read, when they were not.</param>
    /// <returns><see langword="true"/> when the airports were read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        string page,
        [NotNullWhen(true)] out AirportSnapshot? snapshot,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(page);

        snapshot = null;

        var airports = new List<AirportSnapshotEntry>();
        var codes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var found in EmbeddedObjects.Having(page, AirportName))
        {
            if (!found.TryGetValue(Code, out var code)
                || !ObeSelectors.IsAirportCode(code)
                || found.ContainsKey(ResortCode)
                || !EmbeddedObjects.TryGetText(found, AirportName, out var name)
                || !codes.Add(code))
            {
                continue;
            }

            if (!EmbeddedObjects.TryGetText(found, City, out var city))
            {
                error = $"The airport {code} has no city.";
                return false;
            }

            if (!EmbeddedObjects.TryGetText(found, Country, out var country))
            {
                error = $"The airport {code} has no country.";
                return false;
            }

            var state = EmbeddedObjects.TryGetText(found, State, out var text)
                ? text
                : null;

            airports.Add(new AirportSnapshotEntry(code, name, city, state, country));
        }

        if (airports.Count == 0)
        {
            error = "The page lists no airports.";
            return false;
        }

        snapshot = new AirportSnapshot(airports);
        error = null;

        return true;
    }
}
