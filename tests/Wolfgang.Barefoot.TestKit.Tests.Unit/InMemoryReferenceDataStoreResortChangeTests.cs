using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryReferenceDataStoreResortChangeTests
{
    private static readonly Guid Bay = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemoryReferenceDataStore _store = new();



    public InMemoryReferenceDataStoreResortChangeTests()
    {
        _store.Hold(Resort(Bay, 3));
    }



    [Fact]
    public async Task ChangeResortAsync_when_the_version_matches_stores_both_values_and_raises_the_version()
    {
        var write = await _store.ChangeResortAsync(Bay, 3, new ResortEdit("Bay", 25), CancellationToken.None);

        Assert.Equal(ReferenceWriteOutcome.Done, write.Outcome);
        Assert.Equal(Resort(Bay, 4) with { ShortName = "Bay", DriveMinutes = 25 }, write.Value);
    }



    [Fact]
    public async Task ChangeResortAsync_when_the_resort_is_not_held_or_the_version_is_old_says_so()
    {
        Assert.Equal(ReferenceWriteOutcome.NotFound, (await _store.ChangeResortAsync(Guid.Empty, 3, new ResortEdit("Bay", 25), CancellationToken.None)).Outcome);
        Assert.Equal(ReferenceWriteOutcome.Stale, (await _store.ChangeResortAsync(Bay, 2, new ResortEdit("Bay", 25), CancellationToken.None)).Outcome);
    }



    [Fact]
    public async Task ChangeResortAsync_when_given_no_edit_or_cancelled_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("edit", () => _store.ChangeResortAsync(Bay, 3, null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ChangeResortAsync(Bay, 3, new ResortEdit("Bay", 25), new CancellationToken(canceled: true)));
    }



    private static ResortResponse Resort(Guid id, long version)
    {
        return new ResortResponse
        (
            id,
            "RES1",
            "Example Bay Resort",
            ShortName: null,
            Brand.Sandals,
            "North Island",
            GatewayAirportCode: "GGG",
            DriveMinutes: null,
            OfflineSince: null,
            new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero),
            SearchCount: 2,
            version
        );
    }
}
