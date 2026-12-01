using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryVocabularyStoreTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryVocabularyStore _store = new();



    [Fact]
    public async Task ReadValuesAsync_when_values_are_held_gives_them_by_vocabulary_and_then_by_text()
    {
        var ocean = Value(VocabularyKind.RoomView, "Ocean");
        var club = Value(VocabularyKind.RoomLevel, "Club");
        var butler = Value(VocabularyKind.RoomLevel, "Butler");
        _store.Hold(ocean);
        _store.Hold(club);
        _store.Hold(butler);

        Assert.Equal([butler, club, ocean], await _store.ReadValuesAsync(kind: null, CancellationToken.None));
        Assert.Equal([butler, club], await _store.ReadValuesAsync(VocabularyKind.RoomLevel, CancellationToken.None));
        Assert.Empty(await _store.ReadValuesAsync(VocabularyKind.RoomFeature, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRunStartsAsync_when_runs_are_held_gives_their_starts()
    {
        _store.HoldRun(Monday);
        _store.HoldRun(Monday.AddDays(1));

        Assert.Equal([Monday, Monday.AddDays(1)], await _store.ReadRunStartsAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadValuesAsync_when_an_argument_is_missing_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Assert.Throws<ArgumentNullException>("value", () => _store.Hold(null!));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadValuesAsync(kind: null, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadRunStartsAsync(cancelled.Token));
    }



    private static SeenVocabularyValue Value(VocabularyKind kind, string text)
    {
        return new SeenVocabularyValue(Guid.NewGuid(), kind, text, Monday);
    }
}
