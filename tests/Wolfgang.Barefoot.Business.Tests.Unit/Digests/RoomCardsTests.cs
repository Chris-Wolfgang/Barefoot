using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class RoomCardsTests
{
    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherStay = Guid.Parse("20000000-0000-4000-8000-000000000002");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly NamedValue Butler = new(Guid.Parse("30000000-0000-4000-8000-000000000002"), "Butler");

    private static readonly NamedValue Ocean = new(Guid.Parse("30000000-0000-4000-8000-000000000003"), "Ocean");

    private static readonly NamedValue Suite = new(Guid.Parse("30000000-0000-4000-8000-000000000004"), "Suite");

    private static readonly NamedValue Tub = new(Guid.Parse("30000000-0000-4000-8000-000000000005"), "Soaking tub");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);



    [Fact]
    public void Of_when_a_room_has_no_flights_gives_a_card_at_the_room_price()
    {
        var room = Room() with { Level = Club, View = Ocean, Type = Suite, Features = [Tub], RegularAmount = 5200m, Promotion = "Winter sale" };

        var cards = RoomCards.Of(Search(), [room], []);

        var card = Assert.Single(Assert.Single(cards).Value);
        Assert.Equal(North, Assert.Single(cards).Key);
        Assert.Equal(4800m, card.TotalAmount);
        Assert.Null(card.TotalNote);
        Assert.Equal("Garden room", card.RoomName);
        Assert.Equal(["Club level", "Ocean view", "Suite", "Soaking tub"], card.Amenities);
        Assert.Equal(CheckIn, card.CheckIn);
        Assert.Equal(7, card.NightCount);
        Assert.Equal(4800m, card.RoomAmount);
        Assert.Equal(5200m, card.PreviousRoomAmount);
        Assert.Equal("Winter sale", card.Promotion);
        Assert.Empty(card.Flights);
    }



    [Fact]
    public void Of_when_round_trips_were_found_for_the_stay_adds_the_cheapest_and_lists_one_per_airport()
    {
        IReadOnlyList<FoundFare> fares =
        [
            Fare(Stay, "AAA", 900m),
            Fare(Stay, "AAA", 700m),
            Fare(Stay, "BBB", 650m),
            Fare(OtherStay, "BBB", 100m),
        ];

        var card = Assert.Single(Assert.Single(RoomCards.Of(Search(), [Room()], fares)).Value);

        Assert.Equal(5450m, card.TotalAmount);
        Assert.Equal("with flights from BBB", card.TotalNote);
        Assert.Equal(4800m, card.RoomAmount);
        Assert.Equal([new DigestFlightPrice("BBB", 650m), new DigestFlightPrice("AAA", 700m)], card.Flights);
    }



    [Fact]
    public void Of_when_no_round_trip_of_the_stay_passes_the_flight_limits_leaves_the_room_out()
    {
        var twoStops = Fare(Stay, "AAA", 700m) with { Outbound = [Leg(6, 8), Leg(9, 11), Leg(12, 14)] };
        var slow = Fare(Stay, "BBB", 650m) with { Return = [Leg(6, 20)] };

        Assert.Empty(RoomCards.Of(Search() with { MaxStopCount = 1 }, [Room()], [twoStops]));
        Assert.Empty(RoomCards.Of(Search() with { MaxFlightMinutes = 600 }, [Room()], [slow]));
        Assert.Single(RoomCards.Of(Search() with { MaxStopCount = 2, MaxFlightMinutes = 840 }, [Room()], [twoStops, slow]));
    }



    [Fact]
    public void Of_when_a_room_is_sold_out_or_has_no_price_leaves_it_out()
    {
        IReadOnlyList<FoundRoom> rooms =
        [
            Room() with { IsSoldOut = true },
            Room() with { TotalAmount = null },
        ];

        Assert.Empty(RoomCards.Of(Search(), rooms, []));
    }



    [Fact]
    public void Of_when_the_search_filters_rooms_keeps_the_rooms_that_pass()
    {
        var search = Search() with { Levels = [Club, Butler], RequiredFeatures = [Tub], MaxDriveMinutes = 60 };
        IReadOnlyList<FoundRoom> rooms =
        [
            Room() with { RoomName = "Kept", Level = Butler, Features = [Tub] },
            Room() with { RoomName = "No level", Features = [Tub] },
            Room() with { RoomName = "No tub", Level = Club },
            Room() with { RoomName = "Too far", ResortId = South, Level = Club, Features = [Tub] },
        ];

        var cards = RoomCards.Of(search, rooms, []);

        Assert.Equal("Kept", Assert.Single(Assert.Single(cards).Value).RoomName);
    }



    [Theory]
    [InlineData(5500, 1)]
    [InlineData(5499, 0)]
    public void Of_when_the_total_with_flights_is_at_or_over_the_limit_keeps_or_drops_the_room(int limit, int count)
    {
        var cards = RoomCards.Of(Search() with { MaxTotalAmount = limit }, [Room()], [Fare(Stay, "AAA", 700m)]);

        Assert.Equal(count, cards.Count);
    }



    [Fact]
    public void Of_when_rooms_are_at_several_resorts_groups_the_cards_by_resort()
    {
        IReadOnlyList<FoundRoom> rooms =
        [
            Room() with { RoomName = "One" },
            Room() with { RoomName = "Two", ResortId = South },
            Room() with { RoomName = "Three" },
        ];

        var cards = RoomCards.Of(Search(), rooms, []);

        Assert.Equal(["One", "Three"], cards[North].Select(card => card.RoomName));
        Assert.Equal(["Two"], cards[South].Select(card => card.RoomName));
    }



    [Fact]
    public void Of_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("search", () => RoomCards.Of(null!, [], []));
        Assert.Throws<ArgumentNullException>("rooms", () => RoomCards.Of(Search(), null!, []));
        Assert.Throws<ArgumentNullException>("fares", () => RoomCards.Of(Search(), [], null!));
    }



    [Fact]
    public void Shows_when_a_room_passes_the_filters_its_price_and_its_flights_says_so()
    {
        var search = Search() with { Levels = [Club], MaxDriveMinutes = 60, MaxTotalAmount = 5500 };

        Assert.True(RoomCards.Shows(search, Room() with { Level = Club }, [Fare(Stay, "AAA", 700m)]));
        Assert.True(RoomCards.Shows(search, Room() with { Level = Club }, []));
    }



    [Fact]
    public void Shows_when_a_rule_of_the_digest_keeps_the_room_out_says_no()
    {
        var search = Search() with { Levels = [Club], MaxDriveMinutes = 60, MaxTotalAmount = 5500 };

        Assert.False(RoomCards.Shows(search, Room(), []));
        Assert.False(RoomCards.Shows(search, Room() with { Level = Club, ResortId = South }, []));
        Assert.False(RoomCards.Shows(search, Room() with { Level = Club, IsSoldOut = true }, []));
        Assert.False(RoomCards.Shows(search, Room() with { Level = Club }, [Fare(Stay, "AAA", 701m)]));
    }



    [Fact]
    public void Shows_when_the_resort_is_not_in_the_search_does_not_limit_the_drive()
    {
        var search = Search() with { MaxDriveMinutes = 60 };

        Assert.True(RoomCards.Shows(search, Room() with { ResortId = Stay }, []));
    }



    [Fact]
    public void Shows_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("search", () => RoomCards.Shows(null!, Room(), []));
        Assert.Throws<ArgumentNullException>("room", () => RoomCards.Shows(Search(), null!, []));
        Assert.Throws<ArgumentNullException>("faresOfStay", () => RoomCards.Shows(Search(), Room(), null!));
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
                new DigestSearchResort(South, "STH", "South Point", ShortName: null, DriveMinutes: 90, WasLookedUp: true),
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
            TotalAmount = 4800m,
        };
    }



    private static FoundFare Fare(Guid stay, string airportCode, decimal amount)
    {
        return new FoundFare
        {
            SearchItemId = stay,
            OriginAirportCode = airportCode,
            FareAmount = amount,
            Outbound = [Leg(8, 11)],
            Return = [Leg(14, 17)],
        };
    }



    private static FoundLeg Leg(int departHour, int arriveHour)
    {
        return new FoundLeg
        (
            CheckIn,
            new TimeOnly(departHour, 0),
            "AAA",
            DepartureTimeZoneId: null,
            new TimeOnly(arriveHour, 0),
            "BBB",
            ArrivalTimeZoneId: null,
            IsOvernight: false
        );
    }
}
