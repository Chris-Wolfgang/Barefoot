using System.Globalization;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// The resorts of one island in the editor's resort picker (DESIGN §12), with where their flights land.
/// </summary>
/// <param name="Island">The island.</param>
/// <param name="Gateways">The codes of the airports its resorts are reached through, such as <c>UVF</c>; empty when none is known.</param>
/// <param name="Resorts">Its resorts, by name.</param>
internal sealed record IslandGroup(string Island, string Gateways, IReadOnlyList<ResortPickItem> Resorts)
{
    /// <summary>The number of its resorts that are chosen.</summary>
    public int ChosenCount => Resorts.Count(resort => resort.IsChosen);



    /// <summary>"2 of 3".</summary>
    public string Chosen => string.Create(CultureInfo.InvariantCulture, $"{ChosenCount} of {Resorts.Count}");



    /// <summary>
    /// The islands of a brand's resorts, by name. A chosen resort of another brand is there too, so nothing
    /// is searched that the person cannot see.
    /// </summary>
    /// <param name="resorts">Every resort.</param>
    /// <param name="brand">The brand of the search.</param>
    /// <param name="chosen">The resorts chosen.</param>
    public static IReadOnlyList<IslandGroup> Of(IEnumerable<ResortResponse> resorts, Brand brand, IReadOnlyCollection<Guid> chosen)
    {
        return resorts
            .Where(resort => resort.Brand == brand || chosen.Contains(resort.Id))
            .GroupBy(resort => resort.Island, StringComparer.OrdinalIgnoreCase)
            .OrderBy(island => island.Key, StringComparer.OrdinalIgnoreCase)
            .Select(island => new IslandGroup(island.Key, GatewaysOf(island), ItemsOf(island, chosen)))
            .ToList();
    }



    private static string GatewaysOf(IEnumerable<ResortResponse> resorts)
    {
        return string.Join
        (
            ", ",
            resorts
                .Select(resort => resort.GatewayAirportCode)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        );
    }



    private static List<ResortPickItem> ItemsOf(IEnumerable<ResortResponse> resorts, IReadOnlyCollection<Guid> chosen)
    {
        return resorts
            .OrderBy(resort => resort.Name, StringComparer.OrdinalIgnoreCase)
            .Select(resort => new ResortPickItem(resort.Id, resort.Name, NoteOf(resort), chosen.Contains(resort.Id)))
            .ToList();
    }



    /// <summary>"SLU · 90 min from UVF", or that the site no longer lists it.</summary>
    private static string NoteOf(ResortResponse resort)
    {
        if (resort.OfflineSince is { } since)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{resort.Code} \u00b7 offline on the site since {since:d MMM yyyy}");
        }

        return resort is { DriveMinutes: { } minutes, GatewayAirportCode: { } gateway }
            ? string.Create(CultureInfo.InvariantCulture, $"{resort.Code} \u00b7 {minutes} min from {gateway}")
            : resort.Code;
    }
}
