using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// <see cref="VocabularyAges"/> answers one page of the room vocabulary values, each with its age,
/// and refuses a page that is not valid for the list asked for.
/// </summary>
public sealed class VocabularyAgesPageTests
{
    private static readonly Guid Club = Guid.Parse("30000000-0000-4000-8000-000000000001");

    private static readonly Guid Ocean = Guid.Parse("30000000-0000-4000-8000-000000000002");

    private static readonly Guid Butler = Guid.Parse("30000000-0000-4000-8000-000000000003");

    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryVocabularyStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly VocabularyAges _ages;



    public VocabularyAgesPageTests()
    {
        _ages = new VocabularyAges(_store, _settings);
        _store.Hold(new SeenVocabularyValue(Ocean, VocabularyKind.RoomView, "Ocean", Monday.AddDays(5)));
        _store.Hold(new SeenVocabularyValue(Club, VocabularyKind.RoomLevel, "Club", Monday));
        _store.Hold(new SeenVocabularyValue(Butler, VocabularyKind.RoomLevel, "Butler", Monday.AddDays(6)));

        for (var day = 0; day <= 6; day++)
        {
            _store.HoldRun(Monday.AddDays(day).AddHours(-1));
        }
    }



    [Fact]
    public async Task ListAsync_when_a_page_is_asked_for_gives_its_values_with_their_age_and_the_cursors()
    {
        var first = await _ages.ListAsync(kind: null, find: null, new PageRequest(Size: 2), CancellationToken.None);
        var second = await _ages.ListAsync(kind: null, find: null, new PageRequest(After: first.NextCursor, Size: 2), CancellationToken.None);

        Assert.Equal
        (
            [
                new VocabularyValueResponse(Butler, VocabularyKind.RoomLevel, "Butler", Monday.AddDays(6), RunsSinceSeenCount: 0, IsStale: false, SearchCount: null),
                new VocabularyValueResponse(Club, VocabularyKind.RoomLevel, "Club", Monday, RunsSinceSeenCount: 6, IsStale: true, SearchCount: null),
            ],
            first.Items
        );
        Assert.Equal((0, 3, (string?)null), (first.FirstItemIndex, first.TotalCount, first.PreviousCursor));
        Assert.Equal(["Ocean"], second.Items.Select(value => value.Value));
        Assert.Equal((2, 3), (second.FirstItemIndex, second.TotalCount));
        Assert.NotNull(second.PreviousCursor);
        Assert.Null(second.NextCursor);
    }



    [Fact]
    public async Task ListAsync_when_the_setting_is_changed_judges_staleness_by_it()
    {
        _settings.Set(VocabularySettings.StaleAfterRuns, 7);

        var page = await _ages.ListAsync(VocabularyKind.RoomLevel, "clu", new PageRequest(), CancellationToken.None);

        Assert.False(Assert.Single(page.Items).IsStale);
    }



    [Theory]
    [InlineData(VocabularyKind.RoomView, null)]
    [InlineData(VocabularyKind.RoomLevel, "c")]
    [InlineData(null, null)]
    public async Task ListAsync_when_the_cursor_is_from_another_list_refuses_it(VocabularyKind? kind, string? find)
    {
        var first = await _ages.ListAsync(VocabularyKind.RoomLevel, find: null, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _ages.ListAsync(kind, find, new PageRequest(After: first.NextCursor, Size: 1), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListAsync_when_the_page_is_malformed_or_missing_throws()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _ages.ListAsync(kind: null, find: null, new PageRequest(Sort: "code"), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => _ages.ListAsync(kind: null, find: null, null!, CancellationToken.None));
    }
}
