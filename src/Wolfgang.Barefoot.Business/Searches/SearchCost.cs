using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// What one search adds to a run, as the search editor's footer shows it: resorts × check-in dates
/// → room lookups, and airports → flight lookups (DESIGN §12, Search editor).
/// </summary>
/// <param name="ResortCount">How many resorts the search looks up.</param>
/// <param name="CheckInCount">How many check-in dates its window has.</param>
/// <param name="RoomLookupCount">How many room lookups that makes.</param>
/// <param name="AirportCount">How many departure airports it has; zero without flights.</param>
/// <param name="FlightLookupCount">
/// How many flight lookups that makes; zero without flights. Resorts that share a gateway airport
/// share their flight lookups.
/// </param>
public sealed record SearchCost
(
    int ResortCount,
    int CheckInCount,
    int RoomLookupCount,
    int AirportCount,
    int FlightLookupCount
)
{
    /// <summary>Every lookup the search adds: rooms and flights.</summary>
    public int LookupCount => RoomLookupCount + FlightLookupCount;



    /// <summary>
    /// The cost of a search, counted by the same function that builds a run's work list
    /// (<see cref="Expander"/>), so the footer and the run cannot disagree.
    /// </summary>
    /// <param name="search">The search, with its window resolved and its resorts supplied.</param>
    /// <exception cref="ArgumentException">The search is one <see cref="Expander.Expand"/> refuses.</exception>
    public static SearchCost Of(SearchToExpand search)
    {
        ArgumentNullException.ThrowIfNull(search);

        var expansion = Expander.Expand([search]);

        return new SearchCost
        (
            Distinct(expansion.Requests, request => request.Key.ResortId),
            Distinct(expansion.Requests, request => request.Key.CheckIn),
            expansion.Requests.Count,
            Distinct(expansion.FlightSets, set => set.OriginAirportId),
            expansion.FlightSets.Count
        );
    }



    private static int Distinct<TItem, TKey>(IEnumerable<TItem> items, Func<TItem, TKey> key)
    {
        return items
            .Select(key)
            .Distinct()
            .Count();
    }
}
