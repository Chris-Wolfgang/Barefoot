using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

public sealed class VocabularyAgesTests
{
    private static readonly Guid Club = Guid.Parse("30000000-0000-4000-8000-000000000001");

    private static readonly Guid Ocean = Guid.Parse("30000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryVocabularyStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly VocabularyAges _ages;



    public VocabularyAgesTests()
    {
        _ages = new VocabularyAges(_store, _settings);
        _store.Hold(new SeenVocabularyValue(Ocean, VocabularyKind.RoomView, "Ocean", Monday.AddDays(5)));
        _store.Hold(new SeenVocabularyValue(Club, VocabularyKind.RoomLevel, "Club", Monday));

        for (var day = 0; day <= 6; day++)
        {
            _store.HoldRun(Monday.AddDays(day).AddHours(-1));
        }
    }



    [Fact]
    public async Task ListAsync_when_runs_have_passed_since_a_value_was_seen_counts_them_and_says_whether_it_is_stale()
    {
        var values = await _ages.ListAsync(kind: null, CancellationToken.None);

        Assert.Equal
        (
            [
                new VocabularyValueResponse(Club, VocabularyKind.RoomLevel, "Club", Monday, RunsSinceSeenCount: 6, IsStale: true, SearchCount: null),
                new VocabularyValueResponse(Ocean, VocabularyKind.RoomView, "Ocean", Monday.AddDays(5), RunsSinceSeenCount: 1, IsStale: false, SearchCount: null),
            ],
            values
        );
    }



    [Theory]
    [InlineData(6, true)]
    [InlineData(7, false)]
    public async Task ListAsync_when_the_setting_is_at_or_over_the_runs_passed_marks_or_spares_the_value(int staleAfter, bool isStale)
    {
        _settings.Set(VocabularySettings.StaleAfterRuns, staleAfter);

        var club = Assert.Single(await _ages.ListAsync(VocabularyKind.RoomLevel, CancellationToken.None));

        Assert.Equal(6, club.RunsSinceSeenCount);
        Assert.Equal(isStale, club.IsStale);
    }



    [Fact]
    public async Task ListAsync_when_a_kind_is_named_or_nothing_is_held_gives_only_what_matches()
    {
        Assert.Equal("Ocean", Assert.Single(await _ages.ListAsync(VocabularyKind.RoomView, CancellationToken.None)).Value);
        Assert.Empty(await _ages.ListAsync(VocabularyKind.RoomFeature, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new VocabularyAges(null!, _settings));
        Assert.Throws<ArgumentNullException>("settings", () => new VocabularyAges(_store, null!));
    }
}
