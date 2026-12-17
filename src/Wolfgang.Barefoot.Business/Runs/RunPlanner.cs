using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Works out what a new run covers: which active searches run, which are left out and why, and the
/// work list of those that run (DESIGN §4 and §5).
/// </summary>
public static class RunPlanner
{
    /// <summary>
    /// Plans a run over the active searches.
    /// </summary>
    /// <param name="searches">Every active search, in the order they were created.</param>
    /// <param name="today">The day the run starts.</param>
    /// <param name="minimumLeadDays">How many days ahead the earliest check-in is.</param>
    /// <exception cref="ArgumentException">A search is not valid (see <see cref="Expander"/>).</exception>
    public static RunPlan Plan
    (
        IReadOnlyList<ActiveSearch> searches,
        DateOnly today,
        int minimumLeadDays
    )
    {
        ArgumentNullException.ThrowIfNull(searches);

        var planned = new List<PlannedSearch>();
        var skipped = new List<SkippedSearch>();
        var toExpand = new List<SearchToExpand>();

        // A stable sort: searches with the same run order stay in the order they were created.
        foreach (var search in searches.OrderByDescending(search => search.RunOrder))
        {
            var window = WindowResolver.Resolve(search.Window, today, minimumLeadDays);
            var online = search
                .Resorts
                .Where(resort => resort.IsOnline)
                .ToList();

            if (window is not { } dates)
            {
                skipped.Add(new SkippedSearch(search.SearchId, SkipKind.WindowPassed, Passed(search.Window)));
            }
            else if (online.Count == 0)
            {
                skipped.Add(new SkippedSearch(search.SearchId, SkipKind.NoResortOnline, dates));
            }
            else
            {
                planned.Add(new PlannedSearch(search.SearchId, dates, Offline(search)));
                toExpand.AddRange(Parts(search, dates, online));
            }
        }

        return new RunPlan(planned, skipped, Expander.Expand(toExpand));
    }



    /// <summary>
    /// The dates of a window that has passed. Only a one-time window passes; a recurring one comes
    /// round again.
    /// </summary>
    private static ResolvedWindow Passed(CheckInWindow window)
    {
        var oneTime = (OneTimeWindow)window;

        return new ResolvedWindow(oneTime.First, oneTime.Last);
    }



    private static List<Guid> Offline(ActiveSearch search)
    {
        return search
            .Resorts
            .Where(resort => !resort.IsOnline)
            .Select(resort => resort.ResortId)
            .Distinct()
            .ToList();
    }



    /// <summary>
    /// The search as the expander takes it. A search with flights is given in two parts when some of
    /// its resorts have no gateway airport: those resorts are looked up for rooms alone.
    /// </summary>
    private static IEnumerable<SearchToExpand> Parts
    (
        ActiveSearch search,
        ResolvedWindow window,
        List<ActiveSearchResort> online
    )
    {
        var whole = new SearchToExpand
        {
            SearchId = search.SearchId,
            Resorts = [],
            Window = window,
            NightCount = search.NightCount,
            AdultCount = search.AdultCount,
            ChildCount = search.ChildCount,
            InfantCount = search.InfantCount,
            RunOrder = search.RunOrder,
            Cabin = search.Cabin,
            DepartureAirportIds = search.DepartureAirportIds,
        };

        if (search.Cabin is null)
        {
            return [whole with { Resorts = Resorts(online) }];
        }

        var parts = new List<SearchToExpand>();
        var flown = online
            .Where(resort => resort.GatewayAirportId is not null)
            .ToList();
        var roomsAlone = online
            .Where(resort => resort.GatewayAirportId is null)
            .ToList();

        // Stryker disable once Equality : a part with no resorts plans no lookups, so planning it or not changes nothing a test can see.
        if (flown.Count > 0)
        {
            parts.Add(whole with { Resorts = Resorts(flown) });
        }

        // Stryker disable once Equality : a part with no resorts plans no lookups, so planning it or not changes nothing a test can see.
        if (roomsAlone.Count > 0)
        {
            parts.Add(whole with { Resorts = Resorts(roomsAlone), Cabin = null, DepartureAirportIds = [] });
        }

        return parts;
    }



    private static List<ExpandResort> Resorts(List<ActiveSearchResort> resorts)
    {
        return resorts
            .Select(resort => new ExpandResort(resort.ResortId, resort.GatewayAirportId ?? Guid.Empty))
            .ToList();
    }
}
