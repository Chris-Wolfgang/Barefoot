using System.Globalization;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The lines of a digest's "What was searched" that say what the run looked up and which filters
/// the digest applied (DESIGN §9). The line on how much completed is <c>DigestNotices.Completion</c>.
/// </summary>
public static class DigestCriteria
{
    private const string Separator = " · ";



    /// <summary>
    /// What the run looked up: the check-in window, the nights, who travels, and the flights.
    /// </summary>
    /// <param name="searched">The search as resolved for the run.</param>
    public static string Searched(SearchedFor searched)
    {
        ArgumentNullException.ThrowIfNull(searched);

        string[] parts =
        [
            "Check-in " + Window(searched.FirstCheckIn, searched.LastCheckIn),
            Count(searched.NightCount, "night", "nights"),
            Travellers(searched),
            Flights(searched),
        ];

        return string.Join(Separator, parts) + ".";
    }



    /// <summary>
    /// Which filters the digest applied to what the run found.
    /// </summary>
    /// <param name="filters">The digest filters of the search, with their values named.</param>
    public static string Showing(ShownFilters filters)
    {
        ArgumentNullException.ThrowIfNull(filters);

        string?[] candidates =
        [
            Choice(filters.LevelNames, " level"),
            Choice(filters.ViewNames, " view"),
            Choice(filters.TypeNames, suffix: ""),
            .. filters.RequiredFeatureNames,
            filters.MaxTotalAmount is { } amount ? $"up to {DigestRenderer.Money(amount)} total" : null,
            filters.MaxDriveMinutes is { } drive ? $"up to {Duration(drive)} drive" : null,
            filters.MaxFlightMinutes is { } flight ? $"up to {Duration(flight)} flight time" : null,
            Stops(filters.MaxStopCount),
        ];

        var parts = candidates
            .Where(part => part is not null)
            .ToList();

        return parts.Count == 0
            ? "Showing: every room."
            : "Showing: " + string.Join(Separator, parts) + ".";
    }



    /// <summary>
    /// A window as "Feb 15 – Mar 15, 2027": the year once when both ends are in it, one date when
    /// the window is a single day.
    /// </summary>
    private static string Window(DateOnly first, DateOnly last)
    {
        var end = last.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

        if (first == last)
        {
            return end;
        }

        var start = first.ToString(first.Year == last.Year ? "MMM d" : "MMM d, yyyy", CultureInfo.InvariantCulture);

        return $"{start} – {end}";
    }



    private static string Travellers(SearchedFor searched)
    {
        string?[] candidates =
        [
            Count(searched.AdultCount, "adult", "adults"),
            searched.ChildCount > 0 ? Count(searched.ChildCount, "child", "children") : null,
            searched.InfantCount > 0 ? Count(searched.InfantCount, "infant", "infants") : null,
        ];

        return string.Join(", ", candidates.Where(part => part is not null));
    }



    private static string Flights(SearchedFor searched)
    {
        if (searched.DepartureAirportCodes.Count == 0)
        {
            return "no flights";
        }

        var from = "flights from " + List(searched.DepartureAirportCodes, "and");

        return searched.Cabin is { } cabin
            ? $"{from}, {CabinName(cabin)}"
            : from;
    }



    private static string CabinName(Cabin cabin)
    {
        return cabin switch
        {
            Cabin.PremiumEconomy => "premium economy",
            Cabin.Business => "business",
            Cabin.First => "first",
            _ => "economy",
        };
    }



    private static string? Choice(IReadOnlyList<string> names, string suffix)
    {
        return names.Count == 0
            ? null
            : List(names, "or") + suffix;
    }



    private static string? Stops(int? maxStopCount)
    {
        return maxStopCount switch
        {
            null => null,
            0 => "nonstop",
            { } most => "up to " + Count(most, "stop", "stops"),
        };
    }



    /// <summary>
    /// Minutes as "45 min", "2 h" or "9 h 30 min".
    /// </summary>
    private static string Duration(int minutes)
    {
        var hours = minutes / 60;
        var rest = minutes % 60;

        if (hours == 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{rest} min");
        }

        return rest == 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours} h")
            : string.Create(CultureInfo.InvariantCulture, $"{hours} h {rest} min");
    }



    private static string Count(int count, string one, string many)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{count} {(count == 1 ? one : many)}");
    }



    /// <summary>
    /// "A", "A and B", "A, B and C".
    /// </summary>
    private static string List(IReadOnlyList<string> items, string lastJoin)
    {
        return items.Count == 1
            ? items[0]
            : $"{string.Join(", ", items.Take(items.Count - 1))} {lastJoin} {items[^1]}";
    }
}
