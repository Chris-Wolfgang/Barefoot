using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// <see cref="InMemoryVocabularyStore.ListValuesAsync"/> pages the values as the database does: by
/// text and then by id, narrowed by vocabulary and by text found.
/// </summary>
public sealed class InMemoryVocabularyStorePageTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);

    private static readonly SeenVocabularyValue Butler = Value(1, VocabularyKind.RoomLevel, "Butler");

    private static readonly SeenVocabularyValue ClubLevel = Value(2, VocabularyKind.RoomLevel, "Club");

    private static readonly SeenVocabularyValue ClubType = Value(3, VocabularyKind.RoomType, "Club");

    private static readonly SeenVocabularyValue Ocean = Value(4, VocabularyKind.RoomView, "Ocean");

    private readonly InMemoryVocabularyStore _store = new();



    public InMemoryVocabularyStorePageTests()
    {
        _store.Hold(Ocean);
        _store.Hold(ClubType);
        _store.Hold(Butler);
        _store.Hold(ClubLevel);
    }



    [Fact]
    public async Task ListValuesAsync_when_paged_forward_gives_the_values_by_text_and_then_by_id()
    {
        var first = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Size: 2)), CancellationToken.None);
        var second = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(After: first.NextCursor, Size: 2)), CancellationToken.None);

        Assert.Equal([Butler, ClubLevel], first.Items);
        Assert.Equal(4, first.TotalCount);
        Assert.Equal([ClubType, Ocean], second.Items);
        Assert.Null(second.NextCursor);
    }



    [Fact]
    public async Task ListValuesAsync_when_paged_back_gives_the_values_before_the_cursor()
    {
        var first = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Size: 3)), CancellationToken.None);
        var second = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(After: first.NextCursor, Size: 3)), CancellationToken.None);

        var back = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Before: second.PreviousCursor, Size: 2)), CancellationToken.None);

        Assert.Equal([Ocean], second.Items);
        Assert.Equal([ClubLevel, ClubType], back.Items);
    }



    [Fact]
    public async Task ListValuesAsync_when_ordered_down_gives_the_values_from_the_last()
    {
        var first = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(Sort: "-value", Size: 2)), CancellationToken.None);
        var second = await _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest(After: first.NextCursor, Sort: "-value", Size: 2)), CancellationToken.None);

        Assert.Equal([Ocean, ClubType], first.Items);
        Assert.Equal([ClubLevel, Butler], second.Items);
    }



    [Fact]
    public async Task ListValuesAsync_when_a_kind_and_text_are_named_gives_the_matching_values_only()
    {
        var levels = await _store.ListValuesAsync(VocabularyKind.RoomLevel, find: null, Query(new PageRequest()), CancellationToken.None);
        var clubs = await _store.ListValuesAsync(kind: null, find: " cLu ", Query(new PageRequest()), CancellationToken.None);
        var blank = await _store.ListValuesAsync(kind: null, find: " ", Query(new PageRequest()), CancellationToken.None);

        Assert.Equal([Butler, ClubLevel], levels.Items);
        Assert.Equal([ClubLevel, ClubType], clubs.Items);
        Assert.Equal(2, clubs.TotalCount);
        Assert.Equal(4, blank.Items.Count);
    }



    [Fact]
    public async Task ListValuesAsync_when_the_query_is_missing_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListValuesAsync(kind: null, find: null, null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListValuesAsync(kind: null, find: null, Query(new PageRequest()), cancelled.Token));
    }



    private static PageQuery Query(PageRequest request)
    {
        Assert.True(PageQuery.TryResolve(request, ReferenceLists.VocabularyFields, ReferenceLists.ByValue, out var query));

        return query;
    }



    private static SeenVocabularyValue Value(int id, VocabularyKind kind, string text)
    {
        return new SeenVocabularyValue(new Guid(id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0), kind, text, Monday);
    }
}
