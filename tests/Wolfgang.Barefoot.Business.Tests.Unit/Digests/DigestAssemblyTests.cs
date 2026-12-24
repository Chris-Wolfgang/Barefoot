using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestAssemblyTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid West = Guid.Parse("10000000-0000-4000-8000-000000000003");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DigestLayout Layout = new("Example Trips", "for example resorts", MaxRoomsPerResort: 2);

    private static readonly TestDigestLinks Links = new();



    [Fact]
    public void Of_when_rooms_were_found_gives_the_header_the_count_and_the_links()
    {
        var digest = DigestAssembly.Of(Parts([Room(North, "One", 4800m), Room(South, "Two", 5100m)]), Layout, Links);

        Assert.Equal("Example Trips", digest.ProductName);
        Assert.Equal("for example resorts", digest.Tagline);
        Assert.Equal("Winter week", digest.SearchName);
        Assert.Equal(new DateOnly(2026, 11, 4), digest.SearchedOn);
        Assert.Equal(2, digest.MatchCount);
        Assert.Empty(digest.Attention);
        Assert.Equal(Links.ForSearch(RunId, SearchId), digest.ResultsUrl);
        Assert.Equal(Links.ForResort(RunId, SearchId, North), digest.Resorts[0].ResultsUrl);
    }



    [Fact]
    public void Of_when_resorts_differ_in_price_puts_the_cheapest_first_and_the_ones_without_a_price_last_by_name()
    {
        var search = Search() with
        {
            Resorts = [Resort(North, "North Bay"), Resort(South, "South Point"), Resort(West, "West End"), Resort(Guid.Parse("10000000-0000-4000-8000-000000000004"), "East Cove")],
        };

        var digest = DigestAssembly.Of(Parts([Room(North, "One", 5100m), Room(South, "Two", 4800m)], search), Layout, Links);

        Assert.Equal(["South Point", "North Bay", "East Cove", "West End"], digest.Resorts.Select(resort => resort.Name));
        Assert.Equal([4800m, 5100m, null, null], digest.Resorts.Select(resort => resort.FromAmount));
    }



    [Fact]
    public void Of_when_a_resort_has_more_rooms_than_a_section_shows_counts_every_match_and_says_how_many_more()
    {
        var digest = DigestAssembly.Of
        (
            Parts([Room(North, "One", 4800m), Room(North, "Two", 4700m), Room(North, "Three", 4900m)]),
            Layout,
            Links
        );

        var north = digest.Resorts[0];
        Assert.Equal(3, digest.MatchCount);
        Assert.Equal(["Two", "One"], north.Rooms.Select(room => room.RoomName));
        Assert.Equal(1, north.MoreCount);
    }



    [Fact]
    public void Of_when_the_run_planned_no_lookups_for_a_resort_shows_it_offline_and_says_so()
    {
        var search = Search() with
        {
            Resorts =
            [
                Resort(North, "North Bay"),
                Resort(West, "West End Resort", shortName: "West End") with { WasLookedUp = false },
                Resort(South, "Alpha Sands") with { WasLookedUp = false },
            ],
        };

        var digest = DigestAssembly.Of(Parts([Room(North, "One", 4800m)], search), Layout, Links);

        Assert.Equal
        (
            [DigestNotices.OfflineResort("Alpha Sands"), DigestNotices.OfflineResort("West End")],
            digest.Attention
        );
        Assert.Equal([false, true, true], digest.Resorts.Select(resort => resort.IsOffline));
        Assert.Equal("West End", digest.Resorts[2].Name);
    }



    [Fact]
    public void Of_when_there_is_a_run_before_gives_how_the_cheapest_total_moved_under_the_filters_of_today()
    {
        var search = Search() with { Levels = [Club] };
        var parts = Parts([Room(North, "One", 4800m) with { Level = Club }, Room(South, "Two", 5000m) with { Level = Club }], search) with
        {
            Previous = new DigestFound
            (
                [
                    Room(North, "One", 5000m) with { Level = Club },
                    Room(North, "Cheaper, no level", 100m),
                ],
                []
            ),
        };

        var digest = DigestAssembly.Of(parts, Layout, Links);

        Assert.Equal(-200m, digest.Resorts[0].ChangeAmount);
        Assert.Null(digest.Resorts[1].ChangeAmount);
    }



    [Fact]
    public void Of_when_only_one_of_the_two_runs_found_flights_gives_no_change()
    {
        var parts = Parts([Room(North, "One", 4800m), Room(South, "Two", 5000m)]);
        var withFlightsToday = parts with
        {
            Found = parts.Found with { Fares = [Fare(1000m)] },
            Previous = new DigestFound([Room(North, "One", 4800m), Room(South, "Two", 5000m)], []),
        };
        var withFlightsBefore = parts with
        {
            Previous = new DigestFound([Room(North, "One", 4800m), Room(South, "Two", 5000m)], [Fare(1000m)]),
        };

        Assert.All(DigestAssembly.Of(withFlightsToday, Layout, Links).Resorts, resort => Assert.Null(resort.ChangeAmount));
        Assert.All(DigestAssembly.Of(withFlightsBefore, Layout, Links).Resorts, resort => Assert.Null(resort.ChangeAmount));
    }



    [Fact]
    public void Of_when_both_runs_found_flights_gives_how_the_total_with_airfare_moved()
    {
        var parts = Parts([Room(North, "One", 4800m)]);
        var both = parts with
        {
            Found = parts.Found with { Fares = [Fare(900m)] },
            Previous = new DigestFound([Room(North, "One", 4800m)], [Fare(1000m)]),
        };

        var digest = DigestAssembly.Of(both, Layout, Links);

        Assert.Equal(5700m, digest.Resorts[0].FromAmount);
        Assert.Equal(-100m, digest.Resorts[0].ChangeAmount);
    }



    [Fact]
    public void Of_when_there_is_no_run_before_gives_no_change()
    {
        var digest = DigestAssembly.Of(Parts([Room(North, "One", 4800m)]), Layout, Links);

        Assert.Null(digest.Resorts[0].ChangeAmount);
    }



    [Fact]
    public void Of_when_the_search_has_filters_and_lookups_failed_says_what_was_searched_shown_and_completed()
    {
        var search = Search() with { Levels = [Club], MaxTotalAmount = 9000m };
        var parts = Parts([], search) with { Progress = new DigestProgress(12, 14, 0, 0) };

        var digest = DigestAssembly.Of(parts, Layout, Links);

        Assert.Equal
        (
            [
                "Check-in Feb 15 – Mar 15, 2027 · 7 nights · 2 adults · no flights.",
                "Showing: Club level · up to $9,000 total.",
                "12 of 14 room lookups completed.",
            ],
            digest.Criteria
        );
        Assert.Equal(0, digest.MatchCount);
    }



    [Fact]
    public void Of_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("parts", () => DigestAssembly.Of(null!, Layout, Links));
        Assert.Throws<ArgumentNullException>("layout", () => DigestAssembly.Of(Parts([]), null!, Links));
        Assert.Throws<ArgumentNullException>("links", () => DigestAssembly.Of(Parts([]), Layout, null!));
    }



    private static DigestParts Parts(IReadOnlyList<FoundRoom> rooms, DigestSearch? search = null)
    {
        return new DigestParts
        {
            RunId = RunId,
            Search = search ?? Search(),
            Found = new DigestFound(rooms, []),
            Progress = new DigestProgress(14, 14, 0, 0),
            SearchedOn = new DateOnly(2026, 11, 4),
        };
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = SearchId,
            SearchRunId = RunId,
            Name = "Winter week",
            OwnerId = Guid.Parse("40000000-0000-4000-8000-000000000002"),
            OwnerAddress = "lee@example.com",
            ExtraAddresses = [],
            RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts = [Resort(North, "North Bay"), Resort(South, "South Point")],
        };
    }



    private static DigestSearchResort Resort(Guid id, string name, string? shortName = null)
    {
        return new DigestSearchResort(id, "RES", name, shortName, DriveMinutes: null, WasLookedUp: true);
    }



    private static FoundRoom Room(Guid resortId, string name, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = resortId,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            RoomName = name,
            TotalAmount = amount,
        };
    }



    /// <summary>
    /// A round trip for the stay every room of these tests is of.
    /// </summary>
    private static FoundFare Fare(decimal amount)
    {
        var leg = new FoundLeg
        (
            CheckIn,
            new TimeOnly(8, 0),
            "AAA",
            DepartureTimeZoneId: null,
            new TimeOnly(11, 0),
            "BBB",
            ArrivalTimeZoneId: null,
            IsOvernight: false
        );

        return new FoundFare
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            OriginAirportCode = "AAA",
            FareAmount = amount,
            Outbound = [leg],
            Return = [leg],
        };
    }
}
