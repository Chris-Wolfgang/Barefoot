using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The vocabulary store reads one page of the room vocabulary values by keyset (ADR 0012 §5): by
/// text and then by id, narrowed by vocabulary and by text found. On SQLite.
/// </summary>
public sealed class VocabularyStorePageTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task ListValuesAsync_when_paged_forward_gives_the_values_by_text_and_then_by_id()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new VocabularyStore(context);

        var first = await store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Size: 2)), CancellationToken.None);
        var second = await store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(After: first.NextCursor, Size: 2)), CancellationToken.None);

        Assert.Equal
        (
            [
                new SeenVocabularyValue(Id(2), VocabularyKind.RoomLevel, "Butler", Monday.AddDays(1)),
                new SeenVocabularyValue(Id(1), VocabularyKind.RoomLevel, "Club", Monday),
            ],
            first.Items
        );
        Assert.Equal(4, first.TotalCount);
        Assert.Equal([Id(3), Id(4)], second.Items.Select(value => value.Id));
        Assert.Equal((4, 2), (second.TotalCount, second.FirstItemIndex));
        Assert.Null(second.NextCursor);
    }



    [Fact]
    public async Task ListValuesAsync_when_paged_back_gives_the_values_before_the_cursor()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new VocabularyStore(context);

        var first = await store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Size: 3)), CancellationToken.None);
        var second = await store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(After: first.NextCursor, Size: 3)), CancellationToken.None);
        var back = await store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Before: second.PreviousCursor, Size: 2)), CancellationToken.None);

        Assert.Equal([Id(4)], second.Items.Select(value => value.Id));
        Assert.Equal([Id(1), Id(3)], back.Items.Select(value => value.Id));
    }



    [Fact]
    public async Task ListValuesAsync_when_a_kind_is_named_gives_its_values_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var levels = await new VocabularyStore(context).ListValuesAsync(VocabularyKind.RoomLevel, find: null, Query(new PageRequest()), CancellationToken.None);

        Assert.Equal(["Butler", "Club"], levels.Items.Select(value => value.Value));
        Assert.All(levels.Items, value => Assert.Equal(VocabularyKind.RoomLevel, value.Kind));
        Assert.Equal(2, levels.TotalCount);
    }



    [Fact]
    public async Task ListValuesAsync_when_text_is_found_gives_the_values_containing_it_whatever_its_case()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new VocabularyStore(context);

        var clubs = await store.ListValuesAsync(kind: null, find: " cLU ", Query(new PageRequest()), CancellationToken.None);
        var blank = await store.ListValuesAsync(kind: null, find: " ", Query(new PageRequest()), CancellationToken.None);

        Assert.Equal([Id(1), Id(3)], clubs.Items.Select(value => value.Id));
        Assert.Equal(2, clubs.TotalCount);
        Assert.Equal(4, blank.TotalCount);
    }



    [Fact]
    public async Task ListValuesAsync_when_the_query_is_missing_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("query", () => new VocabularyStore(context).ListValuesAsync(kind: null, find: null, null!, CancellationToken.None));
    }



    private static PageQuery Query(PageRequest request)
    {
        Assert.True(PageQuery.TryResolve(request, ReferenceLists.VocabularyFields, ReferenceLists.ByValue, out var query));

        return query;
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.VocabularyValues.AddRange
        (
            Value(1, VocabularyKind.RoomLevel, "Club", Monday),
            Value(4, VocabularyKind.RoomView, "Ocean", Monday.AddDays(2)),
            Value(3, VocabularyKind.RoomType, "Club", Monday),
            Value(2, VocabularyKind.RoomLevel, "Butler", Monday.AddDays(1))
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



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
