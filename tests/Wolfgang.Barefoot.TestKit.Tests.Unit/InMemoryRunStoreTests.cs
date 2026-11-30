using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRunStoreTests
{
    private static readonly Guid Mine = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid Theirs = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly DateTimeOffset Instant = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();



    [Fact]
    public async Task ReadActiveSearchesAsync_when_nothing_is_held_gives_nothing()
    {
        Assert.Empty(await _store.ReadActiveSearchesAsync(CancellationToken.None));
        Assert.Null(await _store.ReadLastRunAsync(CancellationToken.None));
        Assert.Empty(_store.Created);
    }



    [Fact]
    public async Task Hold_when_given_searches_keeps_them_in_the_order_they_were_added()
    {
        _store.Hold(Search(Theirs));
        _store.Hold(Search(Mine));

        var held = await _store.ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal([Theirs, Mine], held.Select(search => search.SearchId));
    }



    [Fact]
    public void Hold_when_the_search_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("search", () => _store.Hold(null!));
    }



    [Fact]
    public async Task ReadLastRunAsync_when_a_last_run_was_set_gives_it()
    {
        var last = new RunState(Mine, RunStatus.Incomplete, Instant);
        _store.LastRun = last;

        Assert.Same(last, await _store.ReadLastRunAsync(CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_given_a_run_keeps_it_and_makes_it_the_last_run()
    {
        var first = Run("schedule");
        var second = Run("person");

        var firstId = await _store.CreateAsync(first, CancellationToken.None);
        var secondId = await _store.CreateAsync(second, CancellationToken.None);

        Assert.NotEqual(Guid.Empty, firstId);
        Assert.NotEqual(firstId, secondId);
        Assert.Equal([first, second], _store.Created);
        Assert.Equal(new RunState(secondId, RunStatus.InProgress, LatestLeaseExpiresUtc: null), _store.LastRun);
    }



    [Fact]
    public async Task CreateAsync_when_the_run_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("run", () => _store.CreateAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task Calls_when_cancelled_throw_and_change_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadActiveSearchesAsync(cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadLastRunAsync(cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.CreateAsync(Run("schedule"), cancelled.Token));
        Assert.Empty(_store.Created);
        Assert.Null(_store.LastRun);
    }



    private static NewRun Run(string trigger)
    {
        return new NewRun
        {
            Trigger = trigger,
            StartedUtc = Instant,
            Searches = [],
            Expansion = Expander.Expand([]),
        };
    }



    private static ActiveSearch Search(Guid id)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [],
            Window = new OneTimeWindow(new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }
}
