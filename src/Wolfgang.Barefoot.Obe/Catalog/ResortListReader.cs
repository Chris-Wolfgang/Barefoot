using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// Reads the resort list and each resort's gateway airport from the Vacation page's own page data
/// (docs/API-NOTES.md, "Catalogs"; Barefoot#89).
/// </summary>
/// <remarks>
/// A resort is an object with a resort code, a name and a country, which is the island; the first
/// object for a code is the one read. A gateway is an object with a resort code and a three-letter
/// gateway airport code. A page with no resorts, or with resorts and no gateway for any of them, is
/// not the page this was written for, and nothing is read from it. Every resort is a
/// <see cref="Brand.Sandals"/> resort: the Beaches resorts are not looked at (ADR 0009 §2).
/// </remarks>
public static class ResortListReader
{
    private const string ResortCode = "rstCode";

    private const string GatewayResortCode = "resortCode";

    private const string Gateway = "gateway";

    private const string Name = "name";

    private const string Country = "country";



    /// <summary>
    /// Reads the resorts.
    /// </summary>
    /// <param name="page">The Vacation page's markup.</param>
    /// <param name="snapshot">The resorts, in page order, when they were read.</param>
    /// <param name="error">What could not be read, when they were not.</param>
    /// <returns><see langword="true"/> when the resorts were read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="page"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        string page,
        [NotNullWhen(true)] out ResortSnapshot? snapshot,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(page);

        snapshot = null;

        var gateways = GatewaysIn(page);
        var resorts = new List<ResortSnapshotEntry>();
        var codes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var found in EmbeddedObjects.Having(page, ResortCode))
        {
            var code = found[ResortCode];

            if (!ObeSelectors.IsResortCode(code)
                || !EmbeddedObjects.TryGetText(found, Name, out var name)
                || !EmbeddedObjects.TryGetText(found, Country, out var island)
                || !codes.Add(code))
            {
                continue;
            }

            resorts.Add(new ResortSnapshotEntry(code, name, Brand.Sandals, island, gateways.GetValueOrDefault(code)));
        }

        if (resorts.Count == 0)
        {
            error = "The page lists no resorts.";
            return false;
        }

        if (resorts.TrueForAll(resort => resort.GatewayAirportCode is null))
        {
            error = $"The page lists {resorts.Count} resorts and no gateway airport for any of them.";
            return false;
        }

        snapshot = new ResortSnapshot(resorts);
        error = null;

        return true;
    }



    private static Dictionary<string, string> GatewaysIn(string page)
    {
        var gateways = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var found in EmbeddedObjects.Having(page, GatewayResortCode))
        {
            if (found.TryGetValue(Gateway, out var airport) && ObeSelectors.IsAirportCode(airport))
            {
                gateways.TryAdd(found[GatewayResortCode], airport);
            }
        }

        return gateways;
    }
}
