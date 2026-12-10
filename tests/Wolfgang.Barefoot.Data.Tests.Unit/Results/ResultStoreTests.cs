using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Data.Results;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Results;

/// <summary>
/// The result store reads the runs of a search for the run picker, and finds the run and search of
/// one search's part of a run, only for a caller who sees the search (DESIGN §12, Results). On SQLite.
/// </summary>
public sealed class ResultStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid NeverRan = Id(12);

    private static readonly Guid Older = Id(40);

    private static readonly Guid Newer = Id(41);

    private static readonly Guid MyOlderPart = Id(50);

    private static readonly Guid MyNewerPart = Id(51);

    private static readonly Guid TheirPart = Id(52);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadRunsAsync_when_the_owner_reads_their_search_gives_each_run_with_its_start_and_outcome()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var runs = await new ResultStore(context).ReadRunsAsync(Mine, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.NotNull(runs);
        Assert.Equal
        (
            [
                new ResultRunResponse(MyOlderPart, Now.AddDays(-7), RunStatus.Complete),
                new ResultRunResponse(MyNewerPart, Now, RunStatus.Incomplete),
            ],
            runs.OrderBy(run => run.CapturedUtc)
        );
    }



    [Fact]
    public async Task ReadRunsAsync_when_the_search_never_ran_gives_no_runs()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var runs = await new ResultStore(context).ReadRunsAsync(NeverRan, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.NotNull(runs);
        Assert.Empty(runs);
    }



    [Fact]
    public async Task ReadRunsAsync_when_the_search_is_another_owners_or_unknown_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ResultStore(context);

        Assert.Null(await store.ReadRunsAsync(Theirs, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Null(await store.ReadRunsAsync(Id(99), Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRunsAsync_when_an_Admin_reads_another_owners_search_gives_its_runs()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var runs = await new ResultStore(context).ReadRunsAsync(Theirs, Visibility.EveryOwner, CancellationToken.None);

        Assert.Equal([TheirPart], runs!.Select(run => run.SearchRunId));
    }



    [Fact]
    public async Task FindSearchRunAsync_when_the_part_is_seen_gives_its_run_and_search()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ResultStore(context);

        Assert.Equal(new SearchRunKey(Older, Mine), await store.FindSearchRunAsync(MyOlderPart, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal(new SearchRunKey(Newer, Theirs), await store.FindSearchRunAsync(TheirPart, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task FindSearchRunAsync_when_the_part_is_another_owners_or_unknown_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new ResultStore(context);

        Assert.Null(await store.FindSearchRunAsync(TheirPart, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Null(await store.FindSearchRunAsync(Id(99), Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => new ResultStore(context: null!));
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
        seed.SearchMatrices.AddRange(Search(Mine, Pat, "Mine"), Search(Theirs, Kim, "Theirs"), Search(NeverRan, Pat, "Never ran"));
        seed.Runs.AddRange
        (
            new Run { Id = Older, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now.AddDays(-7) },
            new Run { Id = Newer, Trigger = "schedule", Status = RunStatus.Incomplete, StartedUtc = Now }
        );
        seed.MatrixRuns.AddRange
        (
            Part(MyOlderPart, Older, Mine, RunStatus.Complete),
            Part(MyNewerPart, Newer, Mine, RunStatus.Incomplete),
            Part(TheirPart, Newer, Theirs, RunStatus.Complete)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static MatrixRun Part
    (
        Guid id,
        Guid runId,
        Guid searchId,
        RunStatus outcome
    )
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = new DateOnly(2027, 1, 9),
            LastCheckIn = new DateOnly(2027, 2, 8),
            Stage = SearchRunStage.Emailed,
            Outcome = outcome,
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
