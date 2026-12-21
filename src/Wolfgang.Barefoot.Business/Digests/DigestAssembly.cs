using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Puts one digest together from what was read for it (DESIGN §9): the summary and the room cards
/// per resort, what was searched and how much completed, and what the reader must not miss.
/// <see cref="DigestRenderer"/> lays the result out.
/// </summary>
public static class DigestAssembly
{
    /// <summary>
    /// The digest of a search for a run.
    /// </summary>
    /// <remarks>
    /// Resorts with a price come first, cheapest first; the others follow in the order of their
    /// names. A resort the run planned no lookups for is shown as offline, with a sentence in the
    /// part the reader must not miss. The price a resort is compared with is the cheapest total of
    /// the run before under the search's filters as they are now.
    /// </remarks>
    /// <param name="parts">What was read for the digest.</param>
    /// <param name="layout">What every digest has in common.</param>
    /// <param name="links">The links into the web UI.</param>
    public static DigestModel Of(DigestParts parts, DigestLayout layout, IDigestLinks links)
    {
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(links);

        var search = parts.Search;
        var cards = RoomCards.Of(search, parts.Found.Rooms, parts.Found.Fares);
        var previousFrom = PreviousCheapest(search, parts.Previous);

        var resorts = search
            .Resorts
            .Select
            (
                resort => SectionOf
                (
                    resort,
                    cards.GetValueOrDefault(resort.Id, []),
                    ComparableFrom(cards.GetValueOrDefault(resort.Id, []), previousFrom.GetValueOrDefault(resort.Id)),
                    layout.MaxRoomsPerResort,
                    links.ForResort(search.SearchRunId, search.SearchId, resort.Id)
                )
            )
            .OrderBy(resort => resort.FromAmount is null)
            .ThenBy(resort => resort.FromAmount)
            .ThenBy(resort => resort.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new DigestModel
        (
            layout.ProductName,
            layout.Tagline,
            search.Name,
            parts.SearchedOn,
            cards.Values.Sum(ofResort => ofResort.Count),
            search
                .Resorts
                .Where(resort => !resort.WasLookedUp)
                .Select(NameOf)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Select(DigestNotices.OfflineResort)
                .ToList(),
            CriteriaOf(search, parts.Progress),
            resorts,
            links.ForSearch(search.SearchRunId, search.SearchId)
        );
    }



    /// <summary>
    /// One resort's section: offline when the run planned no lookups for it.
    /// </summary>
    private static DigestResort SectionOf
    (
        DigestSearchResort resort,
        IReadOnlyList<DigestRoom> matching,
        decimal? previousFromAmount,
        int maxRoomCount,
        Uri resultsUrl
    )
    {
        return resort.WasLookedUp
            ? ResortSection.Of(NameOf(resort), matching, previousFromAmount, maxRoomCount, resultsUrl)
            : ResortSection.Offline(NameOf(resort), resultsUrl);
    }



    /// <summary>
    /// The cheapest room per resort in the run before; empty when there is no run before.
    /// </summary>
    private static Dictionary<Guid, DigestRoom> PreviousCheapest(DigestSearch search, DigestFound? previous)
    {
        if (previous is null)
        {
            return [];
        }

        return RoomCards
            .Of(search, previous.Rooms, previous.Fares)
            .ToDictionary(resort => resort.Key, resort => Cheapest(resort.Value));
    }



    /// <summary>
    /// The total the cheapest room of today is compared with: the cheapest of the run before, when
    /// both include airfare or neither does. A stay whose flights were found in one run and not in
    /// the other differs by about the airfare, which is not a change of price, so it gives
    /// <see langword="null"/>.
    /// </summary>
    private static decimal? ComparableFrom(IReadOnlyList<DigestRoom> matching, DigestRoom? previous)
    {
        if (previous is null || matching.Count == 0)
        {
            return null;
        }

        return HasAirfare(Cheapest(matching)) == HasAirfare(previous)
            ? previous.TotalAmount
            : null;
    }



    private static DigestRoom Cheapest(IReadOnlyList<DigestRoom> rooms)
    {
        return rooms.MinBy(room => room.TotalAmount)!;
    }



    private static bool HasAirfare(DigestRoom room)
    {
        return room.Flights.Count > 0;
    }



    /// <summary>
    /// The lines of "What was searched": what was looked up, what the digest shows, and how much
    /// completed.
    /// </summary>
    private static List<string> CriteriaOf(DigestSearch search, DigestProgress progress)
    {
        var searched = new SearchedFor
        (
            search.FirstCheckIn,
            search.LastCheckIn,
            search.NightCount,
            search.AdultCount,
            search.ChildCount,
            search.InfantCount,
            search.DepartureAirportCodes,
            search.Cabin
        );

        var shown = new ShownFilters
        {
            LevelNames = NamesOf(search.Levels),
            ViewNames = NamesOf(search.Views),
            TypeNames = NamesOf(search.Types),
            RequiredFeatureNames = NamesOf(search.RequiredFeatures),
            MaxTotalAmount = search.MaxTotalAmount,
            MaxDriveMinutes = search.MaxDriveMinutes,
            MaxFlightMinutes = search.MaxFlightMinutes,
            MaxStopCount = search.MaxStopCount,
        };

        return
        [
            DigestCriteria.Searched(searched),
            DigestCriteria.Showing(shown),
            DigestNotices.Completion
            (
                progress.RoomsDoneCount,
                progress.RoomsCount,
                progress.FlightsDoneCount,
                progress.FlightsCount
            ),
        ];
    }



    /// <summary>
    /// The resort's name as the summary shows it: the short one when it has one.
    /// </summary>
    private static string NameOf(DigestSearchResort resort)
    {
        return string.IsNullOrWhiteSpace(resort.ShortName)
            ? resort.Name
            : resort.ShortName;
    }



    private static List<string> NamesOf(IReadOnlyList<NamedValue> values)
    {
        return values
            .Select(value => value.Name)
            .ToList();
    }
}
