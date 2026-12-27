using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store reads the active searches as a run takes them, and the run that was started last
/// (DESIGN §5; ADR 0019). On SQLite.
/// </summary>
public sealed class RunStoreTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Second = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid Away = Id(32);

    private static readonly Guid FirstRun = Id(40);

    private static readonly Guid SecondRun = Id(41);

    private static readonly DateTimeOffset Instant = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new RunStore(null!));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_there_is_no_search_returns_none()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Empty(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_search_is_a_draft_or_inactive_leaves_it_out()
    {
        await using var database = await SeededAsync
        (
            Search(Mine, "Draft", SearchStatus.Draft),
            Search(Second, "Old", SearchStatus.Inactive)
        );
        await using var context = database.NewContext();

        Assert.Empty(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_search_is_active_gives_what_it_looks_up()
    {
        var stored = Search(Mine, "Winter week");
        stored.NightCount = 5;
        stored.AdultCount = 1;
        stored.ChildCount = 2;
        stored.InfantCount = 1;
        stored.RunOrder = 75;
        await using var database = await SeededAsync(stored);
        await using var context = database.NewContext();

        var search = Assert.Single(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));

        Assert.Equal(Mine, search.SearchId);
        Assert.Equal(new RecurringWindow(new MonthDay(1, 9), new MonthDay(2, 20)), search.Window);
        Assert.Equal(5, search.NightCount);
        Assert.Equal(1, search.AdultCount);
        Assert.Equal(2, search.ChildCount);
        Assert.Equal(1, search.InfantCount);
        Assert.Equal(75, search.RunOrder);
        Assert.Null(search.Cabin);
        Assert.Empty(search.DepartureAirportIds);
        Assert.Empty(search.Resorts);
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_the_window_is_one_time_gives_its_dates()
    {
        var stored = Search(Mine, "One week");
        stored.WindowKind = WindowKind.OneTime;
        stored.FirstCheckIn = CheckIn;
        stored.LastCheckIn = CheckIn.AddDays(6);
        await using var database = await SeededAsync(stored);
        await using var context = database.NewContext();

        var search = Assert.Single(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));

        Assert.Equal(new OneTimeWindow(CheckIn, CheckIn.AddDays(6)), search.Window);
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_searches_were_created_at_different_times_gives_the_oldest_first()
    {
        var newer = Search(Mine, "Newer");
        newer.CreatedUtc = Instant.AddDays(1);
        var older = Search(Second, "Older");
        await using var database = await SeededAsync(newer, older);
        await using var context = database.NewContext();

        var searches = await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal([Second, Mine], searches.Select(search => search.SearchId));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_searches_were_created_at_the_same_instant_orders_them_by_id()
    {
        await using var database = await SeededAsync(Search(Second, "B"), Search(Mine, "A"));
        await using var context = database.NewContext();

        var searches = await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal([Mine, Second], searches.Select(search => search.SearchId));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_search_has_resorts_gives_each_with_its_gateway_and_whether_it_is_online()
    {
        await using var database = await SeededAsync(Search(Mine, "Winter week"), Search(Second, "Other"));
        await using (var seed = database.NewContext())
        {
            seed.Airports.Add(Airport(Gateway, "GGG"));
            seed.Resorts.Add(Resort(Cove, "RES2", gateway: null));
            seed.Resorts.Add(Resort(Bay, "RES1", Gateway));
            seed.ResortSpans.Add(Span(Bay, ResortSpanStatus.Offline, ResortSpan.OpenStart, CheckIn));
            seed.ResortSpans.Add(Span(Bay, ResortSpanStatus.Online, CheckIn.AddDays(1), ResortSpan.OpenEnd));
            seed.ResortSpans.Add(Span(Cove, ResortSpanStatus.Online, ResortSpan.OpenStart, CheckIn));
            seed.ResortSpans.Add(Span(Cove, ResortSpanStatus.Offline, CheckIn.AddDays(1), ResortSpan.OpenEnd));
            seed.SearchResorts.Add(new SearchResort { Id = Guid.NewGuid(), SearchMatrixId = Mine, ResortId = Cove });
            seed.SearchResorts.Add(new SearchResort { Id = Guid.NewGuid(), SearchMatrixId = Mine, ResortId = Bay });
            seed.SearchResorts.Add(new SearchResort { Id = Guid.NewGuid(), SearchMatrixId = Second, ResortId = Cove });
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var searches = await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal
        (
            [
                new ActiveSearchResort(Bay, Gateway, IsOnline: true),
                new ActiveSearchResort(Cove, GatewayAirportId: null, IsOnline: false),
            ],
            searches[0].Resorts
        );
        Assert.Equal([new ActiveSearchResort(Cove, GatewayAirportId: null, IsOnline: false)], searches[1].Resorts);
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_resort_has_no_span_says_it_is_not_online()
    {
        await using var database = await SeededAsync(Search(Mine, "Winter week"));
        await using (var seed = database.NewContext())
        {
            seed.Resorts.Add(Resort(Bay, "RES1", gateway: null));
            seed.SearchResorts.Add(new SearchResort { Id = Guid.NewGuid(), SearchMatrixId = Mine, ResortId = Bay });
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var search = Assert.Single(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));

        Assert.False(Assert.Single(search.Resorts).IsOnline);
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_search_includes_flights_gives_its_cabin_and_airports_by_code()
    {
        var stored = Search(Mine, "With flights");
        stored.IncludeFlights = true;
        stored.Cabin = Cabin.Business;
        await using var database = await SeededAsync(stored, Search(Second, "Other"));
        await SeedAirportsAsync(database);
        await using var context = database.NewContext();

        var searches = await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal(Cabin.Business, searches[0].Cabin);
        Assert.Equal([Away, Home], searches[0].DepartureAirportIds);
        Assert.Null(searches[1].Cabin);
        Assert.Empty(searches[1].DepartureAirportIds);
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_flights_are_switched_off_gives_no_cabin_and_no_airports()
    {
        var stored = Search(Mine, "Flights off");
        stored.IncludeFlights = false;
        stored.Cabin = Cabin.Business;
        await using var database = await SeededAsync(stored);
        await SeedAirportsAsync(database);
        await using var context = database.NewContext();

        var search = Assert.Single(await new RunStore(context).ReadActiveSearchesAsync(CancellationToken.None));

        Assert.Null(search.Cabin);
        Assert.Empty(search.DepartureAirportIds);
    }



    [Theory]
    [InlineData(WindowKind.NotSet)]
    [InlineData(WindowKind.OneTime)]
    public async Task ReadActiveSearchesAsync_when_an_active_search_has_no_usable_window_throws(WindowKind kind)
    {
        var stored = Search(Mine, "Broken");
        stored.WindowKind = kind;
        await using var database = await SeededAsync(stored);
        await using var context = database.NewContext();
        var store = new RunStore(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => store.ReadActiveSearchesAsync(CancellationToken.None)
        );

        Assert.Contains(Mine.ToString(), exception.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    public async Task ReadActiveSearchesAsync_when_a_recurring_window_lacks_a_part_throws
    (
        bool firstMonth,
        bool firstDay,
        bool lastMonth,
        bool lastDay
    )
    {
        var stored = Search(Mine, "Broken");
        stored.RecurringFirstMonth = firstMonth ? 1 : null;
        stored.RecurringFirstDay = firstDay ? 9 : null;
        stored.RecurringLastMonth = lastMonth ? 2 : null;
        stored.RecurringLastDay = lastDay ? 20 : null;
        await using var database = await SeededAsync(stored);
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReadActiveSearchesAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadActiveSearchesAsync_when_a_one_time_window_lacks_its_last_date_throws()
    {
        var stored = Search(Mine, "Broken");
        stored.WindowKind = WindowKind.OneTime;
        stored.FirstCheckIn = CheckIn;
        await using var database = await SeededAsync(stored);
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ReadActiveSearchesAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastRunAsync_when_there_is_no_run_returns_null()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Null(await new RunStore(context).ReadLastRunAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastRunAsync_when_there_are_several_runs_gives_the_one_started_last()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(Run(SecondRun, RunStatus.Incomplete, Instant.AddDays(3)));
            seed.Runs.Add(Run(FirstRun, RunStatus.Complete, Instant));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var last = await new RunStore(context).ReadLastRunAsync(CancellationToken.None);

        Assert.NotNull(last);
        Assert.Equal(SecondRun, last.Id);
        Assert.Equal(RunStatus.Incomplete, last.Status);
        Assert.Null(last.LatestLeaseExpiresUtc);
    }



    [Fact]
    public async Task ReadLastRunAsync_when_two_runs_started_at_the_same_instant_gives_the_one_with_the_greater_id()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(Run(SecondRun, RunStatus.Failed, Instant));
            seed.Runs.Add(Run(FirstRun, RunStatus.Complete, Instant));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var last = await new RunStore(context).ReadLastRunAsync(CancellationToken.None);

        Assert.Equal(SecondRun, last!.Id);
    }



    [Theory]
    [InlineData(5, 9, 9)]
    [InlineData(9, 5, 9)]
    [InlineData(5, null, 5)]
    [InlineData(null, 5, 5)]
    public async Task ReadLastRunAsync_when_work_of_the_run_is_leased_gives_the_latest_end
    (
        int? roomLeaseMinutes,
        int? flightLeaseMinutes,
        int expectedMinutes
    )
    {
        await using var database = await SeededWithWorkAsync(roomLeaseMinutes, flightLeaseMinutes);
        await using var context = database.NewContext();

        var last = await new RunStore(context).ReadLastRunAsync(CancellationToken.None);

        Assert.NotNull(last);
        Assert.Equal(SecondRun, last.Id);
        Assert.Equal(RunStatus.InProgress, last.Status);
        Assert.Equal(Instant.AddMinutes(expectedMinutes), last.LatestLeaseExpiresUtc);
    }



    [Fact]
    public async Task ReadLastRunAsync_when_only_an_earlier_run_holds_a_lease_gives_none()
    {
        await using var database = await SeededWithWorkAsync(roomLeaseMinutes: null, flightLeaseMinutes: null);
        await using var context = database.NewContext();

        var last = await new RunStore(context).ReadLastRunAsync(CancellationToken.None);

        Assert.Equal(new RunState(SecondRun, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null), last);
    }



    /// <summary>
    /// Two runs. The earlier one holds leases far in the future on a lookup and a flight set; the
    /// last one has two lookups and two flight sets, one of each leased as asked.
    /// </summary>
    private static async Task<TestDatabase> SeededWithWorkAsync(int? roomLeaseMinutes, int? flightLeaseMinutes)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.Add(Airport(Gateway, "GGG"));
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Resorts.Add(Resort(Bay, "RES1", Gateway));
        seed.Runs.Add(Run(FirstRun, RunStatus.Incomplete, Instant.AddDays(-3)));
        seed.Runs.Add(Run(SecondRun, RunStatus.InProgress, Instant));
        seed.SearchRequests.Add(Request(FirstRun, CheckIn, Instant.AddDays(30)));
        seed.SearchRequests.Add(Request(SecondRun, CheckIn, Lease(roomLeaseMinutes)));
        seed.SearchRequests.Add(Request(SecondRun, CheckIn.AddDays(1), lease: null));
        seed.FlightSets.Add(Flights(FirstRun, CheckIn, Instant.AddDays(30)));
        seed.FlightSets.Add(Flights(SecondRun, CheckIn, Lease(flightLeaseMinutes)));
        seed.FlightSets.Add(Flights(SecondRun, CheckIn.AddDays(1), lease: null));
        await seed.SaveChangesAsync();

        return database;
    }



    private static DateTimeOffset? Lease(int? minutes)
    {
        return minutes is { } given ? Instant.AddMinutes(given) : null;
    }



    private static async Task<TestDatabase> SeededAsync(params SearchMatrix[] searches)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Instant });
        seed.SearchMatrices.AddRange(searches);
        await seed.SaveChangesAsync();

        return database;
    }



    private static async Task SeedAirportsAsync(TestDatabase database)
    {
        await using var seed = database.NewContext();
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Airports.Add(Airport(Away, "AAA"));
        seed.SearchDepartureAirports.Add(new SearchDepartureAirport { Id = Guid.NewGuid(), SearchMatrixId = Mine, AirportId = Home });
        seed.SearchDepartureAirports.Add(new SearchDepartureAirport { Id = Guid.NewGuid(), SearchMatrixId = Mine, AirportId = Away });
        await seed.SaveChangesAsync();
    }



    private static SearchMatrix Search(Guid id, string name, SearchStatus status = SearchStatus.Active)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            RecurringFirstMonth = 1,
            RecurringFirstDay = 9,
            RecurringLastMonth = 2,
            RecurringLastDay = 20,
            CreatedUtc = Instant,
        };
    }



    private static Resort Resort(Guid id, string code, Guid? gateway)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example Bay Resort",
            Brand = Brand.Sandals,
            Island = "Example Island",
            GatewayAirportId = gateway,
            FirstSeenUtc = Instant,
        };
    }



    private static ResortSpan Span
    (
        Guid resort,
        ResortSpanStatus status,
        DateOnly from,
        DateOnly to
    )
    {
        return new ResortSpan { Id = Guid.NewGuid(), ResortId = resort, Status = status, EffDate = from, EndDate = to };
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
            FirstSeenUtc = Instant,
        };
    }



    private static Run Run(Guid id, RunStatus status, DateTimeOffset started)
    {
        return new Run { Id = id, Trigger = "schedule", Status = status, StartedUtc = started };
    }



    private static SearchRequest Request(Guid run, DateOnly checkIn, DateTimeOffset? lease)
    {
        return new SearchRequest
        {
            Id = Guid.NewGuid(),
            RunId = run,
            ResortId = Bay,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(7),
            AdultCount = 2,
            RunOrder = 50,
            Status = WorkStatus.Pending,
            LeasedBy = lease is null ? null : "worker-1",
            LeaseExpiresUtc = lease,
        };
    }



    private static FlightSet Flights(Guid run, DateOnly depart, DateTimeOffset? lease)
    {
        return new FlightSet
        {
            Id = Guid.NewGuid(),
            RunId = run,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = depart,
            ReturnDate = depart.AddDays(7),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = WorkStatus.Pending,
            LeasedBy = lease is null ? null : "worker-1",
            LeaseExpiresUtc = lease,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
