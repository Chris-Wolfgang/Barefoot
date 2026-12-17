using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class CountingRunNoticeStoreTests
{
    private static readonly Guid Owner = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Bay = Guid.Parse("9da4b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");

    private readonly CountingRunNoticeStore _store = new();



    [Fact]
    public async Task ReadFactsAsync_when_called_twice_counts_two_reads_and_gives_the_inner_stores_facts()
    {
        _store.Inner.Hold(Mine, new SearchOwner(Owner, "Winter week"));

        await _store.ReadFactsAsync([Mine], [], CancellationToken.None);
        var facts = await _store.ReadFactsAsync([Mine], [], CancellationToken.None);

        Assert.Equal(2, _store.FactReads);
        Assert.Equal(0, _store.Deactivations);
        Assert.Equal("Winter week", Assert.Single(facts.Searches).Value.Name);
    }



    [Fact]
    public async Task DeactivateAsync_when_called_twice_counts_two_deactivations_and_deactivates_in_the_inner_store()
    {
        _store.Inner.Hold(Mine, new SearchOwner(Owner, "Winter week"));

        Assert.Equal(1, await _store.DeactivateAsync([Mine], CancellationToken.None));
        Assert.Equal(0, await _store.DeactivateAsync([Mine], CancellationToken.None));

        Assert.Equal(2, _store.Deactivations);
        Assert.Equal(0, _store.FactReads);
        Assert.Equal([Mine], _store.Inner.Deactivated);
    }



    [Fact]
    public async Task ReadResortsBackOnlineAsync_when_the_inner_store_holds_a_resort_gives_it_without_counting()
    {
        _store.Inner.HoldBackOnline(Bay);

        var resorts = await _store.ReadResortsBackOnlineAsync(CancellationToken.None);

        Assert.Equal([Bay], resorts);
        Assert.Equal(0, _store.FactReads);
        Assert.Equal(0, _store.Deactivations);
    }
}
