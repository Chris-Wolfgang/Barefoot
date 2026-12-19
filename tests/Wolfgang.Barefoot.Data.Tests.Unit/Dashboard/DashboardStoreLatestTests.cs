using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Dashboard;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Dashboard;

/// <summary>
/// The Dashboard store reads the latest run each search took part in, for the searches list
/// (DESIGN §4; Barefoot#73). On SQLite.
/// </summary>
public sealed class DashboardStoreLatestTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Winter = Id(10);

    private static readonly Guid KimSearch = Id(11);

    private static readonly Guid Unrun = Id(12);

    private static readonly Guid Unasked = Id(13);

    private static readonly Guid Twice = Id(14);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(21);

    private static readonly Guid Older = Id(30);

    private static readonly Guid Newer = Id(31);

    private static readonly Guid SameLow = Id(32);

    private static readonly Guid SameHigh = Id(33);

    private static readonly Guid OlderWinter = Id(40);

    private static readonly Guid NewerWinter = Id(41);

    private static readonly Guid OlderKim = Id(42);

    private static readonly Guid NewerUnasked = Id(43);

    private static readonly Guid LowTwice = Id(44);

    private static readonly Guid HighTwice = Id(45);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 2, 6);



    [Fact]
    public async Task ReadLatestAsync_when_a_search_ran_twice_answers_its_part_of_the_later_run_with_its_lookups_counted()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var latest = await new DashboardStore(context).ReadLatestAsync([Winter], CancellationToken.None);

        Assert.Equal
        (
            new SearchRunFacts
            {
                SearchId = Winter,
                SearchName = "Winter week",
                NightCount = 7,
                AdultCount = 2,
                ChildCount = 1,
                InfantCount = 1,
                IncludeFlights = true,
                RunId = Newer,
                SearchRunId = NewerWinter,
                RunStartedUtc = Now,
                Outcome = RunStatus.InProgress,
                LookupCount = 3,
                DoneLookupCount = 2,
                FailedLookupCount = 1,
                LastCapturedUtc = Now.AddMinutes(25),
            },
            Assert.Single(latest)
        );
    }



    [Fact]
    public async Task ReadLatestAsync_when_searches_have_other_owners_answers_each_one_that_ran_and_none_for_the_rest()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var latest = await new DashboardStore(context).ReadLatestAsync([Winter, KimSearch, Unrun], CancellationToken.None);

        Assert.Equal
        (
            [Winter, KimSearch],
            latest
                .Select(facts => facts.SearchId)
                .Order()
        );
        var kim = Assert.Single(latest, facts => facts.SearchId == KimSearch);
        Assert.Equal(OlderKim, kim.SearchRunId);
        Assert.Equal("window passed", kim.SkipReason);
        Assert.Equal("The worker stopped.", kim.AbortReason);
        Assert.Equal(0, kim.LookupCount);
        Assert.Null(kim.DigestSentUtc);
    }



    [Fact]
    public async Task ReadLatestAsync_when_two_runs_started_at_the_same_instant_answers_the_one_with_the_greater_id()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var latest = await new DashboardStore(context).ReadLatestAsync([Twice], CancellationToken.None);

        Assert.Equal(HighTwice, Assert.Single(latest).SearchRunId);
    }



    [Fact]
    public async Task ReadLatestAsync_when_no_search_is_asked_for_answers_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Empty(await new DashboardStore(context).ReadLatestAsync([], CancellationToken.None));
    }



    [Fact]
    public async Task ReadLatestAsync_when_the_searches_are_null_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "searchIds",
            () => new DashboardStore(context).ReadLatestAsync(null!, CancellationToken.None)
        );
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
        var winter = Search(Winter, Pat, "Winter week");
        winter.ChildCount = 1;
        winter.InfantCount = 1;
        winter.IncludeFlights = true;
        seed.SearchMatrices.AddRange
        (
            winter,
            Search(KimSearch, Kim, "Kim's week"),
            Search(Unrun, Pat, "Someday"),
            Search(Unasked, Pat, "Spring week"),
            Search(Twice, Pat, "Twice week")
        );
        seed.Airports.Add
        (
            new Airport
            {
                Id = Gateway,
                Code = "GGG",
                Name = "Example International",
                City = "Example City",
                Country = "Exampleland",
                FirstSeenUtc = Now,
            }
        );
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
            new Run { Id = Older, Trigger = "schedule", Status = RunStatus.Failed, StartedUtc = Now.AddDays(-1), AbortReason = "The worker stopped." },
            new Run { Id = Newer, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now },
            new Run { Id = SameLow, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-3) },
            new Run { Id = SameHigh, Trigger = "manual", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-3) }
        );
        var kimPart = Part(OlderKim, Older, KimSearch);
        kimPart.Outcome = RunStatus.Failed;
        kimPart.SkipReason = "window passed";
        seed.MatrixRuns.AddRange
        (
            Part(OlderWinter, Older, Winter),
            Part(NewerWinter, Newer, Winter),
            kimPart,
            Part(NewerUnasked, Newer, Unasked),
            Part(LowTwice, SameLow, Twice),
            Part(HighTwice, SameHigh, Twice)
        );
        seed.SearchRequests.AddRange
        (
            Request(Id(60), Newer, 0, WorkStatus.Succeeded, Now.AddMinutes(10)),
            Request(Id(61), Newer, 1, WorkStatus.Failed, Now.AddMinutes(25)),
            Request(Id(62), Newer, 2, WorkStatus.Pending, capturedUtc: null),
            Request(Id(63), Older, 0, WorkStatus.Succeeded, Now.AddDays(-1))
        );
        seed.SearchItems.AddRange
        (
            new SearchItem { Id = Id(70), MatrixRunId = NewerWinter, SearchRequestId = Id(60) },
            new SearchItem { Id = Id(71), MatrixRunId = NewerWinter, SearchRequestId = Id(61) },
            new SearchItem { Id = Id(72), MatrixRunId = NewerWinter, SearchRequestId = Id(62) },
            new SearchItem { Id = Id(73), MatrixRunId = OlderWinter, SearchRequestId = Id(63) }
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



    private static SearchRequest Request
    (
        Guid id,
        Guid runId,
        int dayOffset,
        WorkStatus status,
        DateTimeOffset? capturedUtc
    )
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
            CapturedUtc = capturedUtc,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
