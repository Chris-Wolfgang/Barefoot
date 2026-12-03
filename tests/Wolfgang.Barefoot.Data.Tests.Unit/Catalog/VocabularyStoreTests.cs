using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The vocabulary store reads the discovered room vocabularies and the starts of the runs that
/// read results (DESIGN §7; Barefoot#93). On SQLite.
/// </summary>
public sealed class VocabularyStoreTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task ReadValuesAsync_when_no_kind_is_named_gives_every_value_by_vocabulary_and_then_by_text()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var values = await new VocabularyStore(context).ReadValuesAsync(kind: null, CancellationToken.None);

        Assert.Equal
        (
            [
                new SeenVocabularyValue(Id(2), VocabularyKind.RoomLevel, "Butler", Monday.AddDays(1)),
                new SeenVocabularyValue(Id(1), VocabularyKind.RoomLevel, "Club", Monday),
                new SeenVocabularyValue(Id(3), VocabularyKind.RoomView, "Ocean", Monday.AddDays(2)),
                new SeenVocabularyValue(Id(4), VocabularyKind.RoomFeature, "Soaking tub", Monday),
            ],
            values
        );
    }



    [Fact]
    public async Task ReadValuesAsync_when_a_kind_is_named_gives_its_values_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new VocabularyStore(context);

        var levels = await store.ReadValuesAsync(VocabularyKind.RoomLevel, CancellationToken.None);

        Assert.Equal(["Butler", "Club"], levels.Select(value => value.Value));
        Assert.Equal([Id(2), Id(1)], levels.Select(value => value.Id));
        Assert.Equal([Monday.AddDays(1), Monday], levels.Select(value => value.LastSeenUtc));
        Assert.All(levels, value => Assert.Equal(VocabularyKind.RoomLevel, value.Kind));
        Assert.Empty(await store.ReadValuesAsync(VocabularyKind.RoomType, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRunStartsAsync_when_runs_ended_differently_leaves_out_the_ones_that_failed()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var starts = await new VocabularyStore(context).ReadRunStartsAsync(CancellationToken.None);

        Assert.Equal([Monday, Monday.AddDays(1), Monday.AddDays(3)], starts.Order());
    }



    [Fact]
    public async Task ReadRunStartsAsync_when_there_is_no_run_gives_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new VocabularyStore(context);

        Assert.Empty(await store.ReadRunStartsAsync(CancellationToken.None));
        Assert.Empty(await store.ReadValuesAsync(kind: null, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_database_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new VocabularyStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.VocabularyValues.AddRange
        (
            Value(1, VocabularyKind.RoomLevel, "Club", Monday),
            Value(4, VocabularyKind.RoomFeature, "Soaking tub", Monday),
            Value(3, VocabularyKind.RoomView, "Ocean", Monday.AddDays(2)),
            Value(2, VocabularyKind.RoomLevel, "Butler", Monday.AddDays(1))
        );
        seed.Runs.AddRange
        (
            Run(10, RunStatus.Complete, Monday),
            Run(11, RunStatus.Incomplete, Monday.AddDays(1)),
            Run(12, RunStatus.Failed, Monday.AddDays(2)),
            Run(13, RunStatus.InProgress, Monday.AddDays(3))
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static VocabularyValue Value
    (
        int id,
        VocabularyKind kind,
        string text,
        DateTimeOffset lastSeenUtc
    )
    {
        return new VocabularyValue
        {
            Id = Id(id),
            Kind = kind,
            Value = text,
            FirstSeenUtc = Monday,
            LastSeenUtc = lastSeenUtc,
        };
    }



    private static Run Run(int id, RunStatus status, DateTimeOffset startedUtc)
    {
        return new Run { Id = Id(id), Trigger = "schedule", Status = status, StartedUtc = startedUtc };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
