using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryResultStoreTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly ResultRunResponse MyPart = new
    (
        Guid.Parse("9d0a1b2c-3d4e-4f50-8a1b-2c3d4e5f6071"),
        new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero),
        RunStatus.Complete
    );

    private readonly InMemoryResultStore _store = new();



    public InMemoryResultStoreTests()
    {
        _store.HoldSearch(Mine, Pat);
        _store.HoldSearch(Theirs, Kim);
        _store.HoldRun(Mine, RunId, MyPart);
    }



    [Fact]
    public async Task ReadRunsAsync_when_the_search_is_seen_gives_its_runs()
    {
        var runs = await _store.ReadRunsAsync(Mine, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal([MyPart], runs);
        Assert.Empty((await _store.ReadRunsAsync(Theirs, Visibility.EveryOwner, CancellationToken.None))!);
    }



    [Fact]
    public async Task ReadRunsAsync_when_the_search_is_not_seen_or_not_held_gives_nothing()
    {
        Assert.Null(await _store.ReadRunsAsync(Mine, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.Null(await _store.ReadRunsAsync(Guid.Empty, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task FindSearchRunAsync_when_the_part_is_seen_gives_its_run_and_search()
    {
        var found = await _store.FindSearchRunAsync(MyPart.SearchRunId, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(new SearchRunKey(RunId, Mine), found);
    }



    [Fact]
    public async Task FindSearchRunAsync_when_the_part_is_not_seen_or_not_held_gives_nothing()
    {
        Assert.Null(await _store.FindSearchRunAsync(MyPart.SearchRunId, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.Null(await _store.FindSearchRunAsync(Guid.Empty, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadRunsAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ReadRunsAsync(Mine, Visibility.EveryOwner, cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.FindSearchRunAsync(Guid.Empty, Visibility.EveryOwner, cancelled.Token));
    }



    [Fact]
    public void HoldRun_when_the_run_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => _store.HoldRun(Mine, RunId, run: null!));
    }
}
