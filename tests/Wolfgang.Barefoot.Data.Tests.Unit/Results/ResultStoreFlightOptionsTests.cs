using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Data.Results;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Results;

/// <summary>
/// The result store reads the round trips of one flight set, with their flights each way, only for a
/// caller who sees a search that wanted the set (DESIGN §6 and §12, Results; Barefoot#97). On SQLite.
/// </summary>
public sealed class ResultStoreFlightOptionsTests
{
    private const string Eastern = "America/New_York";

    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid Stay = Id(60);

    private static readonly Guid MyStay = Id(70);

    private static readonly Guid TheirStay = Id(71);

    private static readonly Guid Shared = Id(80);

    private static readonly Guid TheirsOnly = Id(81);

    private static readonly Guid NothingFound = Id(82);

    private static readonly Guid OneStop = Id(90);

    private static readonly Guid OneWay = Id(91);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadFlightOptionsAsync_when_the_owner_reads_a_set_their_search_wanted_gives_each_round_trip_and_fare()
    {
        var options = await ReadAsync(Shared, Visibility.OnlyOf(Pat));

        Assert.Equal
        (
            [(OneStop, 1224.50m), (OneWay, 1262m)],
            options!.Select(option => (option.Id, option.FareAmount)).Order()
        );
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_a_direction_has_a_stop_gives_its_flights_in_the_order_flown_with_their_carriers()
    {
        var oneStop = await OneStopAsync();

        Assert.Equal
        (
            [
                new StoredFlightLeg(new FoundLeg(CheckIn, new TimeOnly(6, 0), "AAA", Eastern, new TimeOnly(8, 10), "MMM", ArrivalTimeZoneId: null, IsOvernight: false), "Example Air", "EX100", "Example Regional", "Main Cabin"),
                new StoredFlightLeg(new FoundLeg(CheckIn, new TimeOnly(10, 0), "MMM", DepartureTimeZoneId: null, new TimeOnly(13, 30), "GGG", ArrivalTimeZoneId: null, IsOvernight: false), "Example Air", "EX200", "Example Air", "Comfort"),
            ],
            oneStop.Outbound.Legs
        );
        Assert.False(oneStop.Outbound.IsOvernight);
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_the_way_back_is_overnight_says_so_and_gives_its_flight()
    {
        var oneStop = await OneStopAsync();

        Assert.True(oneStop.Return.IsOvernight);
        Assert.Equal
        (
            new FoundLeg(CheckIn.AddDays(7), new TimeOnly(22, 0), "GGG", DepartureTimeZoneId: null, new TimeOnly(1, 30), "AAA", Eastern, IsOvernight: true),
            Assert.Single(oneStop.Return.Legs).Times
        );
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_a_direction_was_not_stored_gives_it_with_no_flights()
    {
        var options = await ReadAsync(Shared, Visibility.OnlyOf(Pat));

        var oneWay = Assert.Single(options!, option => option.Id == OneWay);
        Assert.Single(oneWay.Outbound.Legs);
        Assert.Empty(oneWay.Return.Legs);
        Assert.False(oneWay.Return.IsOvernight);
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_the_set_found_nothing_gives_no_round_trips()
    {
        var options = await ReadAsync(NothingFound, Visibility.OnlyOf(Pat));

        Assert.NotNull(options);
        Assert.Empty(options);
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_only_another_owners_search_wanted_the_set_or_it_is_unknown_gives_nothing()
    {
        Assert.Null(await ReadAsync(TheirsOnly, Visibility.OnlyOf(Pat)));
        Assert.Null(await ReadAsync(Id(99), Visibility.EveryOwner));
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_an_Admin_or_the_other_owner_reads_gives_the_round_trips()
    {
        Assert.Single((await ReadAsync(TheirsOnly, Visibility.EveryOwner))!);
        Assert.Single((await ReadAsync(TheirsOnly, Visibility.OnlyOf(Kim)))!);
        Assert.Equal(2, (await ReadAsync(Shared, Visibility.OnlyOf(Kim)))!.Count);
    }



    private static async Task<StoredFlightOption> OneStopAsync()
    {
        var options = await ReadAsync(Shared, Visibility.OnlyOf(Pat));

        return Assert.Single(options!, option => option.Id == OneStop);
    }



    private static async Task<IReadOnlyList<StoredFlightOption>?> ReadAsync(Guid flightSetId, Visibility visibility)
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        return await new ResultStore(context).ReadFlightOptionsAsync(flightSetId, visibility, CancellationToken.None);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser { Oid = Pat, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        seed.SearchMatrices.AddRange(Search(Mine, Pat, "Mine"), Search(Theirs, Kim, "Theirs"));
        seed.Airports.AddRange(Airport(Gateway, "GGG", zone: null), Airport(Home, "AAA", Eastern), Airport(Id(32), "MMM", zone: null));
        seed.Resorts.Add(Resort());
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now });
        seed.MatrixRuns.AddRange(Part(MyPart, Mine), Part(TheirPart, Theirs));
        seed.SearchRequests.Add(Request());
        seed.SearchItems.AddRange
        (
            new SearchItem { Id = MyStay, MatrixRunId = MyPart, SearchRequestId = Stay },
            new SearchItem { Id = TheirStay, MatrixRunId = TheirPart, SearchRequestId = Stay }
        );
        seed.FlightSets.AddRange(Flights(Shared, adults: 2), Flights(TheirsOnly, adults: 3), Flights(NothingFound, adults: 4));
        seed.SearchItemFlightSets.AddRange
        (
            new SearchItemFlightSet { Id = Id(100), SearchItemId = MyStay, FlightSetId = Shared },
            new SearchItemFlightSet { Id = Id(101), SearchItemId = TheirStay, FlightSetId = Shared },
            new SearchItemFlightSet { Id = Id(102), SearchItemId = TheirStay, FlightSetId = TheirsOnly },
            new SearchItemFlightSet { Id = Id(103), SearchItemId = MyStay, FlightSetId = NothingFound }
        );
        seed.FlightOptions.AddRange
        (
            new FlightOption { Id = OneStop, FlightSetId = Shared, FareAmount = 1224.50m },
            new FlightOption { Id = OneWay, FlightSetId = Shared, FareAmount = 1262m },
            new FlightOption { Id = Id(92), FlightSetId = TheirsOnly, FareAmount = 999m }
        );
        seed.FlightDirections.AddRange
        (
            new FlightDirection { Id = Id(110), FlightOptionId = OneStop, IsReturn = false },
            new FlightDirection { Id = Id(111), FlightOptionId = OneStop, IsReturn = true, IsOvernight = true },
            new FlightDirection { Id = Id(112), FlightOptionId = OneWay, IsReturn = false }
        );
        seed.FlightLegs.AddRange
        (
            Leg(Id(121), Id(110), 2, ("MMM", "GGG"), (CheckIn, new TimeOnly(10, 0), new TimeOnly(13, 30)), ("EX200", "Example Air", "Comfort")),
            Leg(Id(120), Id(110), 1, ("AAA", "MMM"), (CheckIn, new TimeOnly(6, 0), new TimeOnly(8, 10)), ("EX100", "Example Regional", "Main Cabin")),
            Leg(Id(122), Id(111), 1, ("GGG", "AAA"), (CheckIn.AddDays(7), new TimeOnly(22, 0), new TimeOnly(1, 30)), ("EX300", "Example Air", "Main Cabin"), overnight: true),
            Leg(Id(123), Id(112), 1, ("AAA", "GGG"), (CheckIn, new TimeOnly(8, 0), new TimeOnly(11, 35)), ("EX400", "Example Air", "Main Cabin"))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static FlightLeg Leg
    (
        Guid id,
        Guid directionId,
        int sequence,
        (string From, string To) route,
        (DateOnly Date, TimeOnly Departs, TimeOnly Arrives) times,
        (string Number, string OperatedBy, string Cabin) flight,
        bool overnight = false
    )
    {
        return new FlightLeg
        {
            Id = id,
            FlightDirectionId = directionId,
            Sequence = sequence,
            Carrier = "Example Air",
            FlightNumber = flight.Number,
            OperatingCarrier = flight.OperatedBy,
            CabinName = flight.Cabin,
            FareCode = "Y",
            DepartureDate = times.Date,
            DepartureTime = times.Departs,
            DepartureAirportCode = route.From,
            ArrivalTime = times.Arrives,
            ArrivalAirportCode = route.To,
            IsOvernight = overnight,
        };
    }



    private static FlightSet Flights(Guid id, int adults)
    {
        return new FlightSet
        {
            Id = id,
            RunId = RunId,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = CheckIn,
            ReturnDate = CheckIn.AddDays(7),
            Cabin = Cabin.Economy,
            AdultCount = adults,
            Status = WorkStatus.Succeeded,
        };
    }



    private static MatrixRun Part(Guid id, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = RunId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn,
            Stage = SearchRunStage.Downloaded,
        };
    }



    private static SearchRequest Request()
    {
        return new SearchRequest
        {
            Id = Stay,
            RunId = RunId,
            ResortId = Bay,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = WorkStatus.Succeeded,
        };
    }



    private static Airport Airport(Guid id, string code, string? zone)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Example International",
            City = "Example City",
            Country = "Exampleland",
            TimeZoneId = zone,
            FirstSeenUtc = Now,
        };
    }



    private static Resort Resort()
    {
        return new Resort
        {
            Id = Bay,
            Code = "RES1",
            Name = "Example Resort",
            Brand = Brand.Sandals,
            Island = "Example Island",
            GatewayAirportId = Gateway,
            FirstSeenUtc = Now,
        };
    }



    private static SearchMatrix Search(Guid id, Guid ownerId, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = ownerId,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
