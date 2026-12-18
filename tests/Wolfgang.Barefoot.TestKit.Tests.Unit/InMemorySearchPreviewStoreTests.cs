using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemorySearchPreviewStoreTests
{
    private static readonly PreviewResort Bay = new(new Guid("11111111-1111-1111-1111-111111111111"), "Bay", ShortName: null, GatewayAirportId: null, IsOnline: true);

    private static readonly PreviewResort Cove = new(new Guid("22222222-2222-2222-2222-222222222222"), "Cove", "C", Guid.NewGuid(), IsOnline: false);



    [Fact]
    public async Task ReadResortsAsync_when_asked_for_held_and_unknown_ids_gives_only_the_held_ones_asked_for()
    {
        var store = new InMemorySearchPreviewStore();
        store.Hold(Bay);
        store.Hold(Cove);

        var found = await store.ReadResortsAsync([Cove.ResortId, Guid.NewGuid()], CancellationToken.None);

        Assert.Equal([Cove], found);
    }



    [Fact]
    public async Task ReadResortsAsync_when_given_no_ids_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("resortIds", () => new InMemorySearchPreviewStore().ReadResortsAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ReadResortsAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new InMemorySearchPreviewStore().ReadResortsAsync([], cancelled.Token));
    }
}
