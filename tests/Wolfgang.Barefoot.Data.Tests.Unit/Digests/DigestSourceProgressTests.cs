using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The digest source counts how many of the lookups a search wanted from a run are done
/// (DESIGN §9). On SQLite.
/// </summary>
public sealed class DigestSourceProgressTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid MyPart = Id(50);

    private static readonly Guid TheirPart = Id(51);

    private static readonly Guid OtherRunPart = Id(52);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadProgressAsync_when_lookups_ended_differently_counts_the_answered_ones_as_done()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var progress = await new DigestSource(context).ReadProgressAsync(RunId, Mine, CancellationToken.None);

        Assert.Equal(2, progress.RoomsDoneCount);
        Assert.Equal(4, progress.RoomsCount);
        Assert.Equal(1, progress.FlightsDoneCount);
        Assert.Equal(2, progress.FlightsCount);
        Assert.Equal(1, progress.WaitingCount);
    }



    [Fact]
    public async Task ReadProgressAsync_when_stays_share_a_flight_lookup_counts_it_once()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var progress = await new DigestSource(context).ReadProgressAsync(RunId, Theirs, CancellationToken.None);

        Assert.Equal(new DigestProgress(2, 2, 1, 1), progress);
    }



    [Fact]
    public async Task ReadProgressAsync_when_the_search_has_no_flights_counts_no_flight_lookups()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var progress = await new DigestSource(context).ReadProgressAsync(OtherRunId, Mine, CancellationToken.None);

        Assert.Equal(new DigestProgress(1, 1, 0, 0), progress);
    }



    [Fact]
    public async Task ReadProgressAsync_when_the_search_is_not_part_of_the_run_gives_zeroes()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        Assert.Equal(new DigestProgress(0, 0, 0, 0), await source.ReadProgressAsync(RunId, Id(99), CancellationToken.None));
        Assert.Equal(new DigestProgress(0, 0, 0, 0), await source.ReadProgressAsync(OtherRunId, Theirs, CancellationToken.None));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"));
        seed.Airports.AddRange(Airport(Gateway, "GGG"), Airport(Home, "AAA"));
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay",
                Brand = Brand.Sandals,
                Island = "Example Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Now,
            }
        );
        seed.Runs.AddRange
        (
            new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now },
            new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now }
        );
        seed.MatrixRuns.AddRange(Part(MyPart, RunId, Mine), Part(TheirPart, RunId, Theirs), Part(OtherRunPart, OtherRunId, Mine));
        seed.SearchRequests.AddRange
        (
            Request(Id(60), RunId, 0, WorkStatus.Succeeded),
            Request(Id(61), RunId, 1, WorkStatus.NotAvailable),
            Request(Id(62), RunId, 2, WorkStatus.Failed),
            Request(Id(63), RunId, 3, WorkStatus.Pending),
            Request(Id(64), OtherRunId, 0, WorkStatus.Succeeded)
        );
        seed.SearchItems.AddRange
        (
            Item(Id(70), MyPart, Id(60)),
            Item(Id(71), MyPart, Id(61)),
            Item(Id(72), MyPart, Id(62)),
            Item(Id(73), MyPart, Id(63)),
            Item(Id(74), TheirPart, Id(60)),
            Item(Id(75), TheirPart, Id(61)),
            Item(Id(76), OtherRunPart, Id(64))
        );
        seed.FlightSets.AddRange(Flights(Id(80), 0, WorkStatus.Succeeded), Flights(Id(81), 1, WorkStatus.Failed));
        seed.SearchItemFlightSets.AddRange
        (
            new SearchItemFlightSet { Id = Id(100), SearchItemId = Id(70), FlightSetId = Id(80) },
            new SearchItemFlightSet { Id = Id(101), SearchItemId = Id(71), FlightSetId = Id(81) },
            new SearchItemFlightSet { Id = Id(102), SearchItemId = Id(74), FlightSetId = Id(80) },
            new SearchItemFlightSet { Id = Id(103), SearchItemId = Id(75), FlightSetId = Id(80) }
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static FlightSet Flights(Guid id, int dayOffset, WorkStatus status)
    {
        return new FlightSet
        {
            Id = id,
            RunId = RunId,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = CheckIn.AddDays(dayOffset),
            ReturnDate = CheckIn.AddDays(dayOffset + 7),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = status,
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



    private static SearchRequest Request(Guid id, Guid runId, int dayOffset, WorkStatus status)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = Bay,
            CheckIn = CheckIn.AddDays(dayOffset),
            CheckOut = CheckIn.AddDays(dayOffset + 7),
            AdultCount = 2,
            RunOrder = SearchDefinition.NormalRunOrder,
            Status = status,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem { Id = id, MatrixRunId = partId, SearchRequestId = requestId };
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
