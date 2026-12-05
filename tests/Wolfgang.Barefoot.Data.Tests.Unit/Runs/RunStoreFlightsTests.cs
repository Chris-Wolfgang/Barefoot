using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store keeps the result of a flight-set lookup: each round trip with its way out, its way
/// back and their legs, and where the flight set stands (ADR 0003; DESIGN §6). On SQLite.
/// </summary>
public sealed class RunStoreFlightsTests
{
    private const string Hash = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";

    private const decimal BayRoomAmount = 4000.00m;

    private static readonly Guid Owner = Id(1);

    private static readonly Guid Search = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid FlightSetId = Id(50);

    private static readonly Guid UnlinkedFlightSetId = Id(51);

    private static readonly Guid Part = Id(70);

    private static readonly Guid BayRequest = Id(80);

    private static readonly Guid CoveRequest = Id(81);

    private static readonly Guid Attempt = Id(60);

    private static readonly DateTimeOffset Leased = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Captured = Leased.AddMinutes(1);

    private static readonly DateOnly Depart = new(2027, 1, 9);



    [Fact]
    public async Task ReadFlightSetAttemptAsync_when_the_run_has_the_flight_set_gives_what_its_row_says()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var attempt = await new RunStore(context).ReadFlightSetAttemptAsync(RunId, FlightSetId, CancellationToken.None);

        Assert.NotNull(attempt);
        Assert.Equal(Attempt, attempt.Attempt);
        Assert.Equal(Leased.AddMinutes(5), attempt.LeaseExpiresUtc);
        Assert.Null(attempt.ResultSha256);
    }



    [Fact]
    public async Task ReadFlightSetAttemptAsync_when_the_flight_set_is_unknown_or_of_another_run_returns_null()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        Assert.Null(await store.ReadFlightSetAttemptAsync(RunId, Id(99), CancellationToken.None));
        Assert.Null(await store.ReadFlightSetAttemptAsync(OtherRunId, FlightSetId, CancellationToken.None));
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_result_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("flights", () => store.StoreFlightsAsync(null!, CancellationToken.None));
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreFlightsAsync_when_the_run_has_no_such_flight_set_throws_and_stores_nothing(bool otherRun)
    {
        await using var database = await SeededAsync();
        var flights = otherRun
            ? Result(Itinerary(912.40m)) with { RunId = OtherRunId }
            : Result(Itinerary(912.40m)) with { FlightSetId = Id(99) };

        await Assert.ThrowsAsync<InvalidOperationException>(() => StoreAsync(database, flights));

        await using var context = database.NewContext();
        Assert.Empty(await context.FlightOptions.ToListAsync());
        Assert.Null((await context.FlightSets.SingleAsync()).ResultSha256);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_round_trips_were_found_settles_the_flight_set_and_gives_its_lease_back()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result(Itinerary(912.40m)));

        await using var context = database.NewContext();
        var flightSet = await context.FlightSets.SingleAsync();
        Assert.Equal(WorkStatus.Succeeded, flightSet.Status);
        Assert.Equal(Hash, flightSet.ResultSha256);
        Assert.Equal(Captured, flightSet.CapturedUtc);
        Assert.Null(flightSet.LastError);
        Assert.Null(flightSet.LeasedBy);
        Assert.Null(flightSet.LeaseExpiresUtc);
        Assert.Equal(Attempt, flightSet.Attempt);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_given_round_trips_stores_each_with_its_two_directions_and_their_legs_in_order()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result(Itinerary(912.40m), Itinerary(1040.00m)));

        await using var context = database.NewContext();
        var options = await context
            .FlightOptions
            .OrderBy(option => option.FareAmount)
            .ToListAsync();
        Assert.Equal([912.40m, 1040.00m], options.Select(option => option.FareAmount));
        Assert.All(options, option => Assert.Equal(FlightSetId, option.FlightSetId));
        Assert.Equal(4, await context.FlightDirections.CountAsync());
        Assert.Equal(6, await context.FlightLegs.CountAsync());
        var wayOut = await context.FlightDirections.SingleAsync(direction => direction.FlightOptionId == options[0].Id && !direction.IsReturn);
        var wayBack = await context.FlightDirections.SingleAsync(direction => direction.FlightOptionId == options[0].Id && direction.IsReturn);
        Assert.True(wayOut.IsOvernight);
        Assert.False(wayBack.IsOvernight);
        var legsOut = await context
            .FlightLegs
            .Where(leg => leg.FlightDirectionId == wayOut.Id)
            .OrderBy(leg => leg.Sequence)
            .ToListAsync();
        Assert.Equal([1, 2], legsOut.Select(leg => leg.Sequence));
        Assert.Equal(["HHH", "MMM"], legsOut.Select(leg => leg.DepartureAirportCode));
        var first = legsOut[0];
        Assert.Equal("XX", first.Carrier);
        Assert.Equal("123", first.FlightNumber);
        Assert.Equal("YY", first.OperatingCarrier);
        Assert.Equal("Main Cabin", first.CabinName);
        Assert.Equal("Q", first.FareCode);
        Assert.Equal(Depart, first.DepartureDate);
        Assert.Equal(new TimeOnly(22, 5), first.DepartureTime);
        Assert.Equal(new TimeOnly(1, 40), first.ArrivalTime);
        Assert.Equal("MMM", first.ArrivalAirportCode);
        Assert.True(first.IsOvernight);
        Assert.False(legsOut[1].IsOvernight);
        var legBack = await context.FlightLegs.SingleAsync(leg => leg.FlightDirectionId == wayBack.Id);
        Assert.Equal(1, legBack.Sequence);
        Assert.Equal("GGG", legBack.DepartureAirportCode);
        Assert.Equal(Depart.AddDays(7), legBack.DepartureDate);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_given_a_round_trip_stores_its_total_less_the_room_of_the_resort_the_claim_names()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result(Itinerary(912.40m) with { TotalAmount = 4912.40m }));

        await using var context = database.NewContext();
        Assert.Equal(912.40m, (await context.FlightOptions.SingleAsync()).FareAmount);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_room_code_has_spaces_around_it_still_finds_the_room()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result(Itinerary(912.40m) with { RoomCategoryCode = " BV " }));

        await using var context = database.NewContext();
        Assert.Equal(912.40m, (await context.FlightOptions.SingleAsync()).FareAmount);
    }



    [Theory]
    [InlineData("SO")]
    [InlineData("ZZ")]
    [InlineData("bv")]
    [InlineData("CV")]
    public async Task StoreFlightsAsync_when_the_room_of_a_round_trip_has_no_price_at_that_resort_does_not_store_the_round_trip(string code)
    {
        await using var database = await SeededAsync();

        await StoreAsync
        (
            database,
            Result(Itinerary(912.40m) with { RoomCategoryCode = code }, Itinerary(1040.00m))
        );

        await using var context = database.NewContext();
        Assert.Equal(1040.00m, (await context.FlightOptions.SingleAsync()).FareAmount);
        Assert.Equal(2, await context.FlightDirections.CountAsync());
        Assert.Equal(WorkStatus.Succeeded, (await context.FlightSets.SingleAsync(flights => flights.Id == FlightSetId)).Status);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_flight_set_serves_no_room_lookup_settles_it_and_stores_no_round_trip()
    {
        await using var database = await SeededAsync();
        await using (var seed = database.NewContext())
        {
            seed.FlightSets.Add(Flights(UnlinkedFlightSetId));
            await seed.SaveChangesAsync();
        }

        await StoreAsync(database, Result(Itinerary(912.40m)) with { FlightSetId = UnlinkedFlightSetId });

        await using var context = database.NewContext();
        Assert.Empty(await context.FlightOptions.ToListAsync());
        Assert.Equal(WorkStatus.Succeeded, (await context.FlightSets.SingleAsync(flights => flights.Id == UnlinkedFlightSetId)).Status);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_flight_set_says_another_attempt_or_has_a_result_stores_nothing_and_says_so()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        var otherAttempt = await store.StoreFlightsAsync(Result(Itinerary(912.40m)) with { Attempt = Id(61) }, CancellationToken.None);
        var first = await store.StoreFlightsAsync(Result(Itinerary(912.40m)), CancellationToken.None);
        var again = await store.StoreFlightsAsync(Result(Itinerary(912.40m)), CancellationToken.None);

        Assert.False(otherAttempt);
        Assert.True(first);
        Assert.False(again);
        Assert.Single(await context.FlightOptions.ToListAsync());
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_same_result_is_stored_between_its_read_and_its_write_stores_the_round_trip_once()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(meanwhile => StoreAsync(meanwhile, Result(Itinerary(912.40m))));

        var isStored = await new RunStore(overtaken).StoreFlightsAsync(Result(Itinerary(912.40m)), CancellationToken.None);

        await using var context = database.NewContext();
        Assert.False(isStored);
        Assert.Single(await context.FlightOptions.ToListAsync());
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_site_listed_no_round_trip_stores_a_success_with_none()
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result());

        await using var context = database.NewContext();
        Assert.Equal(WorkStatus.Succeeded, (await context.FlightSets.SingleAsync()).Status);
        Assert.Empty(await context.FlightOptions.ToListAsync());
    }



    [Theory]
    [InlineData(WorkStatus.Failed, "The page timed out.")]
    [InlineData(WorkStatus.NotAvailable, "Flights are not on sale yet.")]
    public async Task StoreFlightsAsync_when_nothing_was_found_keeps_the_note_and_no_round_trip(WorkStatus status, string note)
    {
        await using var database = await SeededAsync();

        await StoreAsync(database, Result() with { Status = status, Note = note });

        await using var context = database.NewContext();
        var flightSet = await context.FlightSets.SingleAsync();
        Assert.Equal(status, flightSet.Status);
        Assert.Equal(note, flightSet.LastError);
        Assert.Equal(Hash, flightSet.ResultSha256);
        Assert.Equal(Captured, flightSet.CapturedUtc);
        Assert.Null(flightSet.LeaseExpiresUtc);
        Assert.Empty(await context.FlightOptions.ToListAsync());
        Assert.Empty(await context.FlightDirections.ToListAsync());
        Assert.Empty(await context.FlightLegs.ToListAsync());
    }



    private static async Task StoreAsync(TestDatabase database, FlightsToStore flights)
    {
        await using var context = database.NewContext();

        await new RunStore(context).StoreFlightsAsync(flights, CancellationToken.None);
    }



    private static FlightsToStore Result(params ScrapedItinerary[] options)
    {
        return new FlightsToStore
        {
            RunId = RunId,
            FlightSetId = FlightSetId,
            Status = WorkStatus.Succeeded,
            Attempt = Attempt,
            ResultSha256 = Hash,
            CapturedUtc = Captured,
            Options = options,
        };
    }



    /// <summary>
    /// A round trip: two legs out, the first of them overnight, and one leg back a week later. Its
    /// total is the airfare and the room "BV" of the first resort.
    /// </summary>
    private static ScrapedItinerary Itinerary(decimal fare)
    {
        var first = new ScrapedLeg
        (
            "XX",
            "123",
            "YY",
            "Main Cabin",
            "Q",
            Depart,
            new TimeOnly(22, 5),
            "HHH",
            new TimeOnly(1, 40),
            "MMM",
            IsOvernight: true
        );
        var second = first with
        {
            FlightNumber = "456",
            DepartureDate = Depart.AddDays(1),
            DepartureTime = new TimeOnly(6, 0),
            DepartureAirportCode = "MMM",
            ArrivalTime = new TimeOnly(9, 30),
            ArrivalAirportCode = "GGG",
            IsOvernight = false,
        };
        var back = second with { DepartureDate = Depart.AddDays(7), DepartureAirportCode = "GGG", ArrivalAirportCode = "HHH" };

        return new ScrapedItinerary
        (
            BayRoomAmount + fare,
            "BV",
            new ScrapedDirection([first, second], IsOvernight: true),
            new ScrapedDirection([back], IsOvernight: false)
        );
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.Add(Airport(Gateway, "GGG"));
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Leased });
        seed.Runs.Add(new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Failed, StartedUtc = Leased.AddDays(-3) });
        seed.FlightSets.Add(Flights(FlightSetId));
        SeedRooms(seed);
        await seed.SaveChangesAsync();

        return database;
    }



    private static FlightSet Flights(Guid id)
    {
        return new FlightSet
        {
            Id = id,
            RunId = RunId,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = id == FlightSetId ? Depart : Depart.AddDays(1),
            ReturnDate = Depart.AddDays(7),
            Cabin = Cabin.Business,
            AdultCount = 2,
            Status = WorkStatus.Pending,
            Attempt = Attempt,
            LeasedBy = "worker-1",
            LeaseExpiresUtc = Leased.AddMinutes(5),
        };
    }



    /// <summary>
    /// One search of two resorts that share the gateway, both served by the flight set. The first
    /// resort, the one a claim names, has the room "BV" at a price and the room "SO" sold out; the
    /// second has "BV" at another price and a room "CV" of its own.
    /// </summary>
    private static void SeedRooms(BarefootDbContext seed)
    {
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Leased });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = Search,
                OwnerId = Owner,
                Name = "Winter week",
                NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Leased,
            }
        );
        seed.Resorts.Add(Resort(Bay, "RES1"));
        seed.Resorts.Add(Resort(Cove, "RES2"));
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Part,
                RunId = RunId,
                SearchMatrixId = Search,
                FirstCheckIn = Depart,
                LastCheckIn = Depart,
                Stage = SearchRunStage.Exploded,
            }
        );
        seed.SearchRequests.Add(Request(CoveRequest, Cove));
        seed.SearchRequests.Add(Request(BayRequest, Bay));
        seed.SearchItems.Add(new SearchItem { Id = Id(91), MatrixRunId = Part, SearchRequestId = CoveRequest, Cabin = Cabin.Business });
        seed.SearchItems.Add(new SearchItem { Id = Id(90), MatrixRunId = Part, SearchRequestId = BayRequest, Cabin = Cabin.Business });
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(101), SearchItemId = Id(91), FlightSetId = FlightSetId });
        seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(90), FlightSetId = FlightSetId });
        seed.RoomCategories.Add(Category(Id(110), Bay, "BV"));
        seed.RoomCategories.Add(Category(Id(111), Bay, "SO"));
        seed.RoomCategories.Add(Category(Id(112), Cove, "BV"));
        seed.RoomCategories.Add(Category(Id(113), Cove, "CV"));
        seed.RoomResults.Add(new RoomResult { Id = Id(120), SearchRequestId = BayRequest, RoomCategoryId = Id(110), TotalAmount = BayRoomAmount });
        seed.RoomResults.Add(new RoomResult { Id = Id(121), SearchRequestId = BayRequest, RoomCategoryId = Id(111), IsSoldOut = true });
        seed.RoomResults.Add(new RoomResult { Id = Id(122), SearchRequestId = CoveRequest, RoomCategoryId = Id(112), TotalAmount = 9999.00m });
        seed.RoomResults.Add(new RoomResult { Id = Id(123), SearchRequestId = CoveRequest, RoomCategoryId = Id(113), TotalAmount = 3000.00m });
    }



    private static SearchRequest Request(Guid id, Guid resort)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = RunId,
            ResortId = resort,
            CheckIn = Depart,
            CheckOut = Depart.AddDays(7),
            AdultCount = 2,
            RunOrder = 50,
            Status = WorkStatus.Succeeded,
        };
    }



    private static RoomCategory Category(Guid id, Guid resort, string code)
    {
        return new RoomCategory { Id = id, ResortId = resort, Code = code, Name = "Example Room", FirstSeenUtc = Leased, LastSeenUtc = Leased };
    }



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example Bay Resort",
            Brand = Brand.Sandals,
            Island = "Example Island",
            GatewayAirportId = Gateway,
            FirstSeenUtc = Leased,
        };
    }



    private static Airport Airport(Guid id, string code)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Example International",
            City = "Example City",
            Country = "Exampleland",
            FirstSeenUtc = Leased,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
