using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRunNoticeStoreTests
{
    private static readonly Guid Owner = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid Bay = Guid.Parse("9da4b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");

    private static readonly Guid Unknown = Guid.Parse("aeb5c6d7-e8f9-4012-9b2c-3d4e5f607182");

    private readonly InMemoryRunNoticeStore _store = new();



    [Fact]
    public async Task ReadFactsAsync_when_searches_and_resorts_are_held_gives_those_asked_for()
    {
        _store.Hold(Mine, new SearchOwner(Owner, "Winter week"));
        _store.Hold(Theirs, new SearchOwner(Owner, "Summer"));
        _store.HoldResort(Bay, "Example Bay Resort");

        var facts = await _store.ReadFactsAsync([Mine, Unknown], [Bay, Unknown], CancellationToken.None);

        var search = Assert.Single(facts.Searches);
        Assert.Equal(Mine, search.Key);
        Assert.Equal(Owner, search.Value.OwnerId);
        Assert.Equal("Winter week", search.Value.Name);
        var resort = Assert.Single(facts.ResortNames);
        Assert.Equal(Bay, resort.Key);
        Assert.Equal("Example Bay Resort", resort.Value);
    }



    [Fact]
    public async Task ReadFactsAsync_when_nothing_asked_for_is_held_gives_nothing()
    {
        _store.Hold(Mine, new SearchOwner(Owner, "Winter week"));
        _store.HoldResort(Bay, "Example Bay Resort");

        var facts = await _store.ReadFactsAsync([], [], CancellationToken.None);

        Assert.Empty(facts.Searches);
        Assert.Empty(facts.ResortNames);
    }



    [Fact]
    public async Task DeactivateAsync_when_a_search_is_held_records_it_once()
    {
        _store.Hold(Mine, new SearchOwner(Owner, "Winter week"));

        Assert.Equal(1, await _store.DeactivateAsync([Mine, Unknown], CancellationToken.None));
        Assert.Equal(0, await _store.DeactivateAsync([Mine], CancellationToken.None));
        Assert.Equal([Mine], _store.Deactivated);
    }



    [Fact]
    public async Task ReadFactsAsync_when_an_argument_is_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("searchIds", () => _store.ReadFactsAsync(null!, [], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("resortIds", () => _store.ReadFactsAsync([], null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadFactsAsync([], [], cancelled.Token));
    }



    [Fact]
    public async Task DeactivateAsync_when_the_searches_are_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("searchIds", () => _store.DeactivateAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.DeactivateAsync([], cancelled.Token));
    }



    [Fact]
    public void Hold_when_the_owner_or_the_name_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("owner", () => _store.Hold(Mine, null!));
        Assert.Throws<ArgumentNullException>("name", () => _store.HoldResort(Bay, null!));
    }



    [Fact]
    public async Task ReadResortsBackOnlineAsync_when_resorts_were_held_as_back_online_gives_them()
    {
        var store = new InMemoryRunNoticeStore();
        var bay = Guid.Parse("10000000-0000-4000-8000-000000000001");

        var before = await store.ReadResortsBackOnlineAsync(CancellationToken.None);
        store.HoldBackOnline(bay);

        Assert.Empty(before);
        Assert.Equal([bay], await store.ReadResortsBackOnlineAsync(CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ReadResortsBackOnlineAsync(new CancellationToken(canceled: true)));
    }
}
