using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.Data.PriceHistory;

namespace Wolfgang.Barefoot.Data.Tests.Unit.PriceHistory;

/// <summary>
/// The price history store reads one room of one stay across runs (DESIGN §12, Price history;
/// Barefoot#100, #102). On SQLite.
/// </summary>
public sealed class PriceHistoryStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Winter = Id(10);

    private static readonly Guid KimSearch = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid Gateway = Id(22);

    private static readonly Guid Phl = Id(23);

    private static readonly Guid Ewr = Id(24);

    private static readonly Guid Ocean = Id(30);

    private static readonly Guid Garden = Id(31);

    private static readonly Guid CoveRoom = Id(32);

    private static readonly Guid First = Id(40);

    private static readonly Guid Second = Id(41);

    private static readonly Guid Third = Id(42);

    private static readonly Guid Running = Id(43);

    private static readonly Guid KimRun = Id(44);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 2, 6);



    [Fact]
    public async Task ReadPricesAsync_when_every_owner_is_asked_for_lists_one_price_per_finished_lookup_oldest_first()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync(Lookup(Ocean), CancellationToken.None);

        Assert.Equal
        (
            [
                new StoredPrice(Now.AddDays(-20).AddMinutes(10), 4800m, CheapestFareAmount: null),
                new StoredPrice(Now.AddDays(-10), RoomAmount: null, CheapestFareAmount: null),
                new StoredPrice(Now.AddDays(-7).AddMinutes(10), 4500m, CheapestFareAmount: null),
                new StoredPrice(Now.AddDays(-5).AddMinutes(10), RoomAmount: null, CheapestFareAmount: null),
            ],
            prices
        );
    }



    [Fact]
    public async Task ReadPricesAsync_when_an_owner_is_given_reads_only_the_lookups_their_searches_asked_for()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Ocean) with { OwnerId = Pat },
            CancellationToken.None
        );

        Assert.Equal
        (
            [Now.AddDays(-20).AddMinutes(10), Now.AddDays(-10), Now.AddDays(-5).AddMinutes(10)],
            prices.Select(price => price.CapturedUtc)
        );
    }



    [Fact]
    public async Task ReadPricesAsync_when_another_owners_search_shares_the_lookup_still_reads_it_for_the_owner()
    {
        await using var database = await SeededAsync();
        await using (var share = database.NewContext())
        {
            share.MatrixRuns.Add(Part(Id(65), Third, KimSearch));
            share.SearchItems.Add(Item(Id(77), Id(65), Id(52)));
            await share.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Garden) with { OwnerId = Pat },
            CancellationToken.None
        );

        Assert.Equal([3000m, null, 2900m], prices.Select(price => price.RoomAmount));
    }



    [Fact]
    public async Task ReadPricesAsync_when_another_room_is_asked_for_reads_that_rooms_prices()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Garden) with { OwnerId = Pat },
            CancellationToken.None
        );

        Assert.Equal([3000m, null, 2900m], prices.Select(price => price.RoomAmount));
    }



    [Fact]
    public async Task ReadPricesAsync_when_an_airport_and_a_cabin_are_given_reads_the_cheapest_fare_that_succeeded_there()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Ocean) with { OwnerId = Pat, DepartureAirportId = Phl, Cabin = Cabin.Economy },
            CancellationToken.None
        );

        Assert.Equal([700m, null, null], prices.Select(price => price.CheapestFareAmount));
    }



    [Fact]
    public async Task ReadPricesAsync_when_no_cabin_is_given_reads_the_cheapest_fare_of_any_cabin()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Ocean) with { OwnerId = Pat, DepartureAirportId = Phl },
            CancellationToken.None
        );

        Assert.Equal([300m, null, null], prices.Select(price => price.CheapestFareAmount));
    }



    [Fact]
    public async Task ReadPricesAsync_when_a_start_is_given_leaves_out_the_prices_read_before_it()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync
        (
            Lookup(Ocean) with { FromUtc = Now.AddDays(-10) },
            CancellationToken.None
        );

        Assert.Equal
        (
            [Now.AddDays(-10), Now.AddDays(-7).AddMinutes(10), Now.AddDays(-5).AddMinutes(10)],
            prices.Select(price => price.CapturedUtc)
        );
    }



    [Fact]
    public async Task ReadPricesAsync_when_two_lookups_ended_at_the_same_instant_lists_the_lesser_id_first()
    {
        await using var database = await SeededAsync();
        await using (var tie = database.NewContext())
        {
            var kims = await tie.SearchRequests.FindAsync(Id(54));
            kims!.CapturedUtc = Now.AddDays(-5).AddMinutes(10);
            await tie.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var prices = await new PriceHistoryStore(context).ReadPricesAsync(Lookup(Ocean), CancellationToken.None);

        Assert.Equal([null, 4500m], prices.Skip(2).Select(price => price.RoomAmount));
    }



    [Fact]
    public async Task ReadPricesAsync_when_given_no_lookup_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => new PriceHistoryStore(context).ReadPricesAsync(null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_is_seen_reads_its_stay_cabin_and_resorts()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var search = await new PriceHistoryStore(context).ReadSearchAsync(Winter, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.NotNull(search);
        Assert.Equal((Pat, 7, 2, 0, 0, Cabin.Business), (search.OwnerId, search.NightCount, search.AdultCount, search.ChildCount, search.InfantCount, search.Cabin));
        Assert.Equal([Bay, Cove], search.ResortIds.Order());
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_belongs_to_someone_else_answers_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new PriceHistoryStore(context).ReadSearchAsync(Winter, Visibility.OnlyOf(Kim), CancellationToken.None));
    }



    [Fact]
    public async Task ReadSearchAsync_when_there_is_no_such_search_answers_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new PriceHistoryStore(context).ReadSearchAsync(Id(99), Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRoomsAsync_when_the_search_found_rooms_at_the_resort_reads_each_with_its_check_in()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new PriceHistoryStore(context).ReadRoomsAsync(Winter, Bay, CancellationToken.None);

        Assert.Equal
        (
            [
                new StoredRoom(Ocean, "Ocean suite", CheckIn),
                new StoredRoom(Ocean, "Ocean suite", CheckIn),
                new StoredRoom(Ocean, "Ocean suite", CheckIn),
                new StoredRoom(Ocean, "Ocean suite", CheckIn),
                new StoredRoom(Ocean, "Ocean suite", CheckIn.AddDays(1)),
                new StoredRoom(Garden, "Garden room", CheckIn),
                new StoredRoom(Garden, "Garden room", CheckIn),
            ],
            rooms
                .OrderByDescending(room => room.Name, StringComparer.Ordinal)
                .ThenBy(room => room.CheckIn)
        );
    }



    [Fact]
    public async Task ReadRoomsAsync_when_another_resort_is_asked_for_reads_only_its_rooms()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var rooms = await new PriceHistoryStore(context).ReadRoomsAsync(Winter, Cove, CancellationToken.None);

        Assert.Equal([new StoredRoom(CoveRoom, "Cove villa", CheckIn)], rooms);
    }



    [Fact]
    public void Constructor_when_given_no_context_throws()
    {
        Assert.Throws<ArgumentNullException>(() => new PriceHistoryStore(null!));
    }



    private static PriceLookup Lookup(Guid roomCategoryId)
    {
        return new PriceLookup(Bay, roomCategoryId, CheckIn, CheckIn.AddDays(7), AdultCount: 2, ChildCount: 0, InfantCount: 0);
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
        seed.SearchMatrices.AddRange
        (
            With(Search(Winter, Pat, "Winter week"), entity => { entity.IncludeFlights = true; entity.Cabin = Cabin.Business; }),
            Search(KimSearch, Kim, "Kim's week")
        );
        seed.Airports.AddRange(Airport(Gateway, "GGG"), Airport(Phl, "PPP"), Airport(Ewr, "EEE"));
        seed.Resorts.AddRange(Resort(Bay, "RES1"), Resort(Cove, "RES2"));
        seed.SearchResorts.AddRange
        (
            new SearchResort { Id = Id(25), SearchMatrixId = Winter, ResortId = Bay },
            new SearchResort { Id = Id(26), SearchMatrixId = Winter, ResortId = Cove },
            new SearchResort { Id = Id(27), SearchMatrixId = KimSearch, ResortId = Bay }
        );
        seed.RoomCategories.AddRange
        (
            new RoomCategory { Id = Ocean, ResortId = Bay, Code = "OCN", Name = "Ocean suite" },
            new RoomCategory { Id = Garden, ResortId = Bay, Code = "GDN", Name = "Garden room" },
            new RoomCategory { Id = CoveRoom, ResortId = Cove, Code = "CVE", Name = "Cove villa" }
        );
        seed.Runs.AddRange
        (
            new Run { Id = First, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-20) },
            new Run { Id = Second, Trigger = "schedule", Status = RunStatus.Incomplete, StartedUtc = Now.AddDays(-10) },
            new Run { Id = Third, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-5) },
            new Run { Id = Running, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now },
            new Run { Id = KimRun, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-7) }
        );
        seed.MatrixRuns.AddRange
        (
            Part(Id(60), First, Winter),
            Part(Id(61), Second, Winter),
            Part(Id(62), Third, Winter),
            Part(Id(63), Running, Winter),
            Part(Id(64), KimRun, KimSearch)
        );
        seed.SearchRequests.AddRange
        (
            Request(Id(50), First, WorkStatus.Succeeded, Now.AddDays(-20).AddMinutes(10)),
            Request(Id(51), Second, WorkStatus.Failed, capturedUtc: null),
            Request(Id(52), Third, WorkStatus.Succeeded, Now.AddDays(-5).AddMinutes(10)),
            Request(Id(53), Running, WorkStatus.Pending, capturedUtc: null),
            Request(Id(54), KimRun, WorkStatus.Succeeded, Now.AddDays(-7).AddMinutes(10)),
            With(Request(Id(55), Third, WorkStatus.Succeeded, Now.AddDays(-5).AddMinutes(20)), entity => { entity.CheckIn = CheckIn.AddDays(1); entity.CheckOut = CheckIn.AddDays(8); }),
            With(Request(Id(56), Third, WorkStatus.Succeeded, Now.AddDays(-5).AddMinutes(30)), entity => { entity.AdultCount = 3; }),
            With(Request(Id(57), Third, WorkStatus.Succeeded, Now.AddDays(-5).AddMinutes(40)), entity => { entity.ResortId = Cove; })
        );
        seed.SearchItems.AddRange
        (
            Item(Id(70), Id(60), Id(50)),
            Item(Id(71), Id(61), Id(51)),
            Item(Id(72), Id(62), Id(52)),
            Item(Id(73), Id(63), Id(53)),
            Item(Id(74), Id(64), Id(54)),
            Item(Id(75), Id(62), Id(55)),
            Item(Id(76), Id(62), Id(57))
        );
        seed.RoomResults.AddRange
        (
            Room(Id(80), Id(50), Ocean, 5000m),
            Room(Id(81), Id(50), Ocean, 4800m),
            Room(Id(82), Id(50), Garden, 3000m),
            With(Room(Id(83), Id(52), Ocean, 4000m), entity => { entity.IsSoldOut = true; }),
            Room(Id(84), Id(52), Garden, 2900m),
            Room(Id(85), Id(52), Ocean, amount: null),
            Room(Id(86), Id(54), Ocean, 4500m),
            Room(Id(87), Id(55), Ocean, 1m),
            Room(Id(88), Id(56), Ocean, 2m),
            Room(Id(89), Id(57), CoveRoom, 3m)
        );
        seed.FlightSets.AddRange
        (
            Flights(Id(90), Phl, Gateway, Cabin.Economy, WorkStatus.Succeeded),
            Flights(Id(91), Phl, Gateway, Cabin.Business, WorkStatus.Succeeded),
            Flights(Id(92), Ewr, Gateway, Cabin.Economy, WorkStatus.Succeeded),
            Flights(Id(93), Phl, Ewr, Cabin.Economy, WorkStatus.Failed)
        );
        seed.SearchItemFlightSets.AddRange
        (
            new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(70), FlightSetId = Id(90) },
            new SearchItemFlightSet { Id = Id(101), SearchItemId = Id(70), FlightSetId = Id(91) },
            new SearchItemFlightSet { Id = Id(102), SearchItemId = Id(70), FlightSetId = Id(92) },
            new SearchItemFlightSet { Id = Id(103), SearchItemId = Id(70), FlightSetId = Id(93) }
        );
        seed.FlightOptions.AddRange
        (
            new FlightOption { Id = Id(110), FlightSetId = Id(90), FareAmount = 900m },
            new FlightOption { Id = Id(111), FlightSetId = Id(90), FareAmount = 700m },
            new FlightOption { Id = Id(112), FlightSetId = Id(91), FareAmount = 300m },
            new FlightOption { Id = Id(113), FlightSetId = Id(92), FareAmount = 100m },
            new FlightOption { Id = Id(114), FlightSetId = Id(93), FareAmount = 50m }
        );
        await seed.SaveChangesAsync();

        return database;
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



    private static Airport Airport(Guid id, string code)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Example International",
            City = "Example City",
            Country = "Exampleland",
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



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(3),
            Stage = SearchRunStage.Downloaded,
        };
    }



    private static SearchRequest Request(Guid id, Guid runId, WorkStatus status, DateTimeOffset? capturedUtc)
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
            Status = status,
            CapturedUtc = capturedUtc,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem { Id = id, MatrixRunId = partId, SearchRequestId = requestId };
    }



    private static RoomResult Room(Guid id, Guid requestId, Guid roomCategoryId, decimal? amount)
    {
        return new RoomResult { Id = id, SearchRequestId = requestId, RoomCategoryId = roomCategoryId, TotalAmount = amount };
    }



    private static FlightSet Flights(Guid id, Guid originId, Guid gatewayId, Cabin cabin, WorkStatus status)
    {
        return new FlightSet
        {
            Id = id,
            RunId = First,
            OriginAirportId = originId,
            GatewayAirportId = gatewayId,
            DepartDate = CheckIn,
            ReturnDate = CheckIn.AddDays(7),
            Cabin = cabin,
            AdultCount = 2,
            Status = status,
        };
    }



    private static T With<T>(T entity, Action<T> change)
    {
        change(entity);

        return entity;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
