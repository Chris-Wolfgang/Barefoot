using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

public sealed class ResultRowsTests
{
    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid FromA = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid FromB = Guid.Parse("60000000-0000-4000-8000-000000000002");

    private static readonly Guid Stored = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly NamedValue Ocean = new(Guid.Parse("30000000-0000-4000-8000-000000000003"), "Ocean");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);



    [Fact]
    public void Of_when_a_room_has_no_flights_gives_a_row_at_the_room_price()
    {
        var room = Room() with { Level = Club, View = Ocean, RegularAmount = 5200m, Promotion = "Save 10%" };

        var row = Assert.Single(ResultRows.Of(Search(), [room], [], PreviousTotals.NoPreviousRun));

        Assert.Equal(Stored, row.Id);
        Assert.Equal(North, row.ResortId);
        Assert.Equal("North Bay", row.ResortName);
        Assert.Equal(CheckIn, row.CheckIn);
        Assert.Equal(7, row.NightCount);
        Assert.Equal("GR", row.RoomCategoryCode);
        Assert.Equal("Garden room", row.RoomName);
        Assert.Equal("Club", row.Level);
        Assert.Equal("Ocean", row.View);
        Assert.Equal(4800m, row.RoomAmount);
        Assert.Equal(5200m, row.RegularAmount);
        Assert.Equal("Save 10%", row.Promotion);
        Assert.Empty(row.Flights);
        Assert.Equal(4800m, row.TotalAmount);
        Assert.Null(row.ChangeAmount);
        Assert.False(row.IsNew);
        Assert.True(row.MatchesFilters);
    }



    [Fact]
    public void Of_when_round_trips_were_found_gives_one_button_per_flight_set_and_adds_the_cheapest()
    {
        IReadOnlyList<FoundFare> fares =
        [
            Fare(FromB, "BBB", 650m),
            Fare(FromA, "AAA", 750m),
            Fare(FromA, "AAA", 700m),
            Fare(FromA, "AAA", 900m) with { SearchItemId = Guid.Empty },
        ];

        var row = Assert.Single(ResultRows.Of(Search(), [Room()], fares, PreviousTotals.NoPreviousRun));

        Assert.Equal
        (
            [(FromA, "AAA", 700m, 750m, 2), (FromB, "BBB", 650m, 650m, 1)],
            row.Flights.Select(set => (set.FlightSetId, set.AirportCode, set.CheapestFareAmount, set.DearestFareAmount, set.OptionCount))
        );
        Assert.Equal(5450m, row.TotalAmount);
    }



    [Fact]
    public void Of_when_a_room_is_sold_out_or_has_no_price_gives_no_row()
    {
        IReadOnlyList<FoundRoom> rooms =
        [
            Room() with { IsSoldOut = true },
            Room() with { TotalAmount = null },
        ];

        Assert.Empty(ResultRows.Of(Search(), rooms, [], PreviousTotals.NoPreviousRun));
    }



    [Fact]
    public void Of_when_the_previous_run_is_given_compares_each_total_with_it()
    {
        var before = ResultRows.Of(Search(), [Room() with { TotalAmount = 5000m }], [], PreviousTotals.NoPreviousRun);
        IReadOnlyList<FoundRoom> rooms =
        [
            Room(),
            Room() with { RoomCategoryCode = "BFS" },
        ];

        var rows = ResultRows.Of(Search(), rooms, [], ResultRows.TotalsOf(before));

        Assert.Equal([(-200m, false), ((decimal?)null, true)], rows.Select(row => (row.ChangeAmount, row.IsNew)));
    }



    [Fact]
    public void Of_when_a_room_does_not_pass_the_digest_filters_keeps_it_unmarked()
    {
        var search = Search() with { Levels = [Club] };

        var rows = ResultRows.Of(search, [Room(), Room() with { Level = Club }], [], PreviousTotals.NoPreviousRun);

        Assert.Equal([false, true], rows.Select(row => row.MatchesFilters));
    }



    [Fact]
    public void Of_when_a_resort_has_a_short_name_or_is_no_longer_in_the_search_names_it_so()
    {
        var search = Search() with
        {
            Resorts = [new DigestSearchResort(North, "NTH", "North Bay Resort", ShortName: "North", DriveMinutes: null, WasLookedUp: true)],
        };

        var rows = ResultRows.Of(search, [Room(), Room() with { ResortId = South }], [], PreviousTotals.NoPreviousRun);

        Assert.Equal(["North", ""], rows.Select(row => row.ResortName));
    }



    [Fact]
    public void Of_when_a_part_is_missing_throws()
    {
        var previous = PreviousTotals.NoPreviousRun;

        Assert.Throws<ArgumentNullException>("search", () => ResultRows.Of(null!, [], [], previous));
        Assert.Throws<ArgumentNullException>("rooms", () => ResultRows.Of(Search(), null!, [], previous));
        Assert.Throws<ArgumentNullException>("fares", () => ResultRows.Of(Search(), [], null!, previous));
        Assert.Throws<ArgumentNullException>("previous", () => ResultRows.Of(Search(), [], [], null!));
        Assert.Throws<ArgumentNullException>("rows", () => ResultRows.TotalsOf(null!));
        Assert.Throws<ArgumentNullException>("resort", () => ResultRows.NameOf(null!));
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001"),
            Name = "Winter week",
            OwnerId = Guid.Parse("40000000-0000-4000-8000-000000000002"),
            OwnerAddress = "lee@example.com",
            ExtraAddresses = [],
            RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = ["AAA", "BBB"],
            Cabin = Cabin.Economy,
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts =
            [
                new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
                new DigestSearchResort(South, "STH", "South Point", ShortName: " ", DriveMinutes: 90, WasLookedUp: false),
            ],
        };
    }



    private static FoundRoom Room()
    {
        return new FoundRoom
        {
            SearchItemId = Stay,
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            RoomName = "Garden room",
            RoomResultId = Stored,
            RoomCategoryCode = "GR",
            TotalAmount = 4800m,
        };
    }



    private static FoundFare Fare(Guid flightSetId, string airportCode, decimal amount)
    {
        return new FoundFare
        {
            SearchItemId = Stay,
            FlightSetId = flightSetId,
            OriginAirportCode = airportCode,
            FareAmount = amount,
            Outbound = [],
            Return = [],
        };
    }
}
