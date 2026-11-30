using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// A digest compares its prices with the latest earlier run in which the search got a digest
/// (Barefoot#112). On SQLite.
/// </summary>
public sealed class DigestSourcePreviousRunTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Oldest = Id(40);

    private static readonly Guid Older = Id(41);

    private static readonly Guid NoDigest = Id(42);

    private static readonly Guid Current = Id(43);

    private static readonly Guid Later = Id(44);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadPreviousRunAsync_when_earlier_runs_gave_the_search_a_digest_gives_the_latest_of_them()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var previous = await new DigestSource(context).ReadPreviousRunAsync(Current, Mine, CancellationToken.None);

        Assert.Equal(Older, previous);
    }



    [Fact]
    public async Task ReadPreviousRunAsync_when_asked_from_a_later_run_counts_a_sent_digest_too()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var previous = await new DigestSource(context).ReadPreviousRunAsync(Later, Mine, CancellationToken.None);

        Assert.Equal(Current, previous);
    }



    [Fact]
    public async Task ReadPreviousRunAsync_when_no_earlier_run_gave_the_search_a_digest_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var source = new DigestSource(context);

        Assert.Null(await source.ReadPreviousRunAsync(Oldest, Mine, CancellationToken.None));
        Assert.Null(await source.ReadPreviousRunAsync(Current, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task ReadPreviousRunAsync_when_the_run_is_not_known_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new DigestSource(context).ReadPreviousRunAsync(Id(99), Mine, CancellationToken.None));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Mine, "Mine"), Search(Theirs, "Theirs"));
        seed.Runs.AddRange
        (
            Run(Oldest, Now.AddDays(-21), RunStatus.Complete),
            Run(Older, Now.AddDays(-14), RunStatus.Incomplete),
            Run(NoDigest, Now.AddDays(-7), RunStatus.Failed),
            Run(Current, Now, RunStatus.Complete),
            Run(Later, Now.AddDays(7), RunStatus.InProgress)
        );
        seed.MatrixRuns.AddRange
        (
            Part(Id(50), Oldest, Mine, SearchRunStage.Emailed),
            Part(Id(51), Older, Mine, SearchRunStage.Aggregated),
            Part(Id(52), NoDigest, Mine, SearchRunStage.Downloaded),
            Part(Id(53), Current, Mine, SearchRunStage.Emailed),
            Part(Id(54), Later, Mine, SearchRunStage.Exploded),
            Part(Id(55), Current, Theirs, SearchRunStage.Downloaded),
            Part(Id(56), NoDigest, Theirs, SearchRunStage.Exploded)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static Run Run(Guid id, DateTimeOffset startedUtc, RunStatus status)
    {
        return new Run { Id = id, Trigger = "schedule", Status = status, StartedUtc = startedUtc };
    }



    private static MatrixRun Part
    (
        Guid id,
        Guid runId,
        Guid searchId,
        SearchRunStage stage
    )
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = new DateOnly(2027, 1, 9),
            LastCheckIn = new DateOnly(2027, 2, 8),
            Stage = stage,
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
