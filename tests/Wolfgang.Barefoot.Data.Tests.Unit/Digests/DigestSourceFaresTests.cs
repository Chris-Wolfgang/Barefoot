using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest source reads every round trip a run found for the stays a search wanted: the
/// airport it leaves from, the airfare, and the flights each way with the airports' time zones
/// (DESIGN §7 to §9). On SQLite.
/// </summary>
public sealed class DigestSourceFaresTests
{
    private const string Eastern = "America/New_York";

    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid NoFlights = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid HomeA = Id(31);

    private static readonly Guid HomeB = Id(32);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid NoFlightsPart = Id(52);

    private static readonly Guid OtherRunPart = Id(53);

    private static readonly Guid Stay = Id(60);

    private static readonly Guid OtherRunStay = Id(61);

    private static readonly Guid MyStay = Id(70);

    private static readonly Guid TheirStay = Id(71);

    private static readonly Guid NoFlightsStay = Id(72);

    private static readonly Guid OtherRunMyStay = Id(73);

    private static readonly Guid FromA = Id(80);

    private static readonly Guid FromB = Id(81);

    private static readonly Guid OtherRunFromA = Id(82);

    private static readonly Guid Direct = Id(90);

    private static readonly Guid OneStop = Id(91);

    private static readonly Guid FromBOption = Id(92);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadFaresAsync_when_the_search_found_round_trips_gives_each_with_its_stay_airport_and_fare()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Mine, CancellationToken.None);

        Assert.Equal(3, fares.Count);
        Assert.All(fares, fare => Assert.Equal(MyStay, fare.SearchItemId));
        Assert.Equal
        (
            [("AAA", 1224.50m), ("AAA", 1262m), ("BBB", 1100m)],
            fares.Select(fare => (fare.OriginAirportCode, fare.FareAmount))
        );
    }



    [Fact]
    public async Task ReadFaresAsync_when_the_search_found_round_trips_gives_each_its_flight_set()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Mine, CancellationToken.None);

        Assert.Equal([FromA, FromA, FromB], fares.Select(fare => fare.FlightSetId));
    }



    [Fact]
    public async Task ReadFaresAsync_when_a_direction_has_a_stop_gives_its_flights_in_the_order_flown()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Mine, CancellationToken.None);

        var oneStop = fares[0];
        Assert.Equal(["AAA", "MMM"], oneStop.Outbound.Select(leg => leg.DepartureAirportCode));
        Assert.Equal(["MMM", "GGG"], oneStop.Outbound.Select(leg => leg.ArrivalAirportCode));
        Assert.Equal(["GGG"], oneStop.Return.Select(leg => leg.DepartureAirportCode));
        Assert.Equal(["AAA"], oneStop.Return.Select(leg => leg.ArrivalAirportCode));
    }



    [Fact]
    public async Task ReadFaresAsync_when_a_flight_is_read_gives_its_times_as_the_site_gave_them()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Mine, CancellationToken.None);

        var first = fares[0].Outbound[0];
        Assert.Equal(CheckIn, first.DepartureDate);
        Assert.Equal(new TimeOnly(6, 0), first.DepartureTime);
        Assert.Equal(new TimeOnly(8, 10), first.ArrivalTime);
        Assert.False(first.IsOvernight);
        Assert.True(fares[0].Return[0].IsOvernight);
        Assert.Equal(CheckIn.AddDays(7), fares[0].Return[0].DepartureDate);
    }



    [Fact]
    public async Task ReadFaresAsync_when_an_airport_has_a_zone_gives_it_and_gives_none_otherwise()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Mine, CancellationToken.None);

        var outbound = fares[0].Outbound;
        Assert.Equal(Eastern, outbound[0].DepartureTimeZoneId);
        Assert.Null(outbound[0].ArrivalTimeZoneId);
        Assert.Null(outbound[1].DepartureTimeZoneId);
        Assert.Null(outbound[1].ArrivalTimeZoneId);
        Assert.Equal(Eastern, fares[0].Return[0].ArrivalTimeZoneId);
    }



    [Fact]
    public async Task ReadFaresAsync_when_two_searches_share_a_flight_set_gives_each_its_own_stay()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(RunId, Theirs, CancellationToken.None);

        Assert.Equal([TheirStay, TheirStay], fares.Select(fare => fare.SearchItemId));
        Assert.Equal(["AAA", "AAA"], fares.Select(fare => fare.OriginAirportCode));
    }



    [Fact]
    public async Task ReadFaresAsync_when_the_search_has_no_flights_or_is_not_part_of_the_run_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        Assert.Empty(await source.ReadFaresAsync(RunId, NoFlights, CancellationToken.None));
        Assert.Empty(await source.ReadFaresAsync(RunId, Id(99), CancellationToken.None));
        Assert.Empty(await source.ReadFaresAsync(Id(99), Mine, CancellationToken.None));
    }



    [Fact]
    public async Task ReadFaresAsync_when_another_run_found_round_trips_for_the_search_leaves_them_out()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var fares = await new DigestSource(context).ReadFaresAsync(OtherRunId, Mine, CancellationToken.None);

        var only = Assert.Single(fares);
        Assert.Equal(OtherRunMyStay, only.SearchItemId);
        Assert.Equal(999m, only.FareAmount);
        Assert.Empty(only.Outbound);
        Assert.Empty(only.Return);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"), Search(NoFlights, "No flights"));
        seed.Airports.AddRange(Airport(Gateway, "GGG", zone: null), Airport(HomeA, "AAA", Eastern), Airport(HomeB, "BBB", zone: null));
        seed.Resorts.Add(Resort(Bay, "RES1"));
        seed.Runs.AddRange(Run(RunId, RunStatus.InProgress), Run(OtherRunId, RunStatus.Complete));
        seed.MatrixRuns.AddRange
        (
            Part(MyPart, RunId, Mine),
            Part(TheirPart, RunId, Theirs),
            Part(NoFlightsPart, RunId, NoFlights),
            Part(OtherRunPart, OtherRunId, Mine)
        );
        seed.SearchRequests.AddRange(Request(Stay, RunId), Request(OtherRunStay, OtherRunId));
        seed.SearchItems.AddRange
        (
            Item(MyStay, MyPart, Stay),
            Item(TheirStay, TheirPart, Stay),
            Item(NoFlightsStay, NoFlightsPart, Stay),
            Item(OtherRunMyStay, OtherRunPart, OtherRunStay)
        );
        seed.FlightSets.AddRange(Flights(FromA, RunId, HomeA), Flights(FromB, RunId, HomeB), Flights(OtherRunFromA, OtherRunId, HomeA));
        seed.SearchItemFlightSets.AddRange
        (
            new SearchItemFlightSet { Id = Id(100), SearchItemId = MyStay, FlightSetId = FromA },
            new SearchItemFlightSet { Id = Id(101), SearchItemId = MyStay, FlightSetId = FromB },
            new SearchItemFlightSet { Id = Id(102), SearchItemId = TheirStay, FlightSetId = FromA },
            new SearchItemFlightSet { Id = Id(103), SearchItemId = OtherRunMyStay, FlightSetId = OtherRunFromA }
        );
        seed.FlightOptions.AddRange
        (
            new FlightOption { Id = Direct, FlightSetId = FromA, FareAmount = 1262m },
            new FlightOption { Id = OneStop, FlightSetId = FromA, FareAmount = 1224.50m },
            new FlightOption { Id = FromBOption, FlightSetId = FromB, FareAmount = 1100m },
            new FlightOption { Id = Id(93), FlightSetId = OtherRunFromA, FareAmount = 999m }
        );
        seed.FlightDirections.AddRange
        (
            new FlightDirection { Id = Id(110), FlightOptionId = OneStop, IsReturn = false },
            new FlightDirection { Id = Id(111), FlightOptionId = OneStop, IsReturn = true },
            new FlightDirection { Id = Id(112), FlightOptionId = Direct, IsReturn = false },
            new FlightDirection { Id = Id(113), FlightOptionId = Direct, IsReturn = true },
            new FlightDirection { Id = Id(114), FlightOptionId = FromBOption, IsReturn = false },
            new FlightDirection { Id = Id(115), FlightOptionId = FromBOption, IsReturn = true }
        );
        seed.FlightLegs.AddRange
        (
            Leg(Id(121), Id(110), 2, "MMM", "GGG", CheckIn, new TimeOnly(10, 0), new TimeOnly(13, 30)),
            Leg(Id(120), Id(110), 1, "AAA", "MMM", CheckIn, new TimeOnly(6, 0), new TimeOnly(8, 10)),
            Leg(Id(122), Id(111), 1, "GGG", "AAA", CheckIn.AddDays(7), new TimeOnly(22, 0), new TimeOnly(1, 30), overnight: true),
            Leg(Id(123), Id(112), 1, "AAA", "GGG", CheckIn, new TimeOnly(8, 0), new TimeOnly(11, 35)),
            Leg(Id(124), Id(113), 1, "GGG", "AAA", CheckIn.AddDays(7), new TimeOnly(14, 0), new TimeOnly(17, 40)),
            Leg(Id(125), Id(114), 1, "BBB", "GGG", CheckIn, new TimeOnly(9, 0), new TimeOnly(12, 0)),
            Leg(Id(126), Id(115), 1, "GGG", "BBB", CheckIn.AddDays(7), new TimeOnly(13, 0), new TimeOnly(16, 0))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static FlightLeg Leg
    (
        Guid id,
        Guid directionId,
        int sequence,
        string from,
        string to,
        DateOnly date,
        TimeOnly departs,
        TimeOnly arrives,
        bool overnight = false
    )
    {
        return new FlightLeg
        {
            Id = id,
            FlightDirectionId = directionId,
            Sequence = sequence,
            Carrier = "Example Air",
            FlightNumber = "EX123",
            OperatingCarrier = "Example Regional",
            CabinName = "Main Cabin",
            FareCode = "Y",
            DepartureDate = date,
            DepartureTime = departs,
            DepartureAirportCode = from,
            ArrivalTime = arrives,
            ArrivalAirportCode = to,
            IsOvernight = overnight,
        };
    }



    private static FlightSet Flights(Guid id, Guid runId, Guid originId)
    {
        return new FlightSet
        {
            Id = id,
            RunId = runId,
            OriginAirportId = originId,
            GatewayAirportId = Gateway,
            DepartDate = CheckIn,
            ReturnDate = CheckIn.AddDays(7),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = WorkStatus.Succeeded,
        };
    }



    private static Run Run(Guid id, RunStatus status)
    {
        return new Run { Id = id, Trigger = "schedule", Status = status, StartedUtc = Now };
    }



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn,
            Stage = SearchRunStage.Downloaded,
        };
    }



    private static SearchRequest Request(Guid id, Guid runId)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = Bay,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = WorkStatus.Succeeded,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem { Id = id, MatrixRunId = partId, SearchRequestId = requestId };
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



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example " + code,
            Brand = Brand.Sandals,
            Island = "Example Island",
            GatewayAirportId = Gateway,
            FirstSeenUtc = Now,
        };
    }



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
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
