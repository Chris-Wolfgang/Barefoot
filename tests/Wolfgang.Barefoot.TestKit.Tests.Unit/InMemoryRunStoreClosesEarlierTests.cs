using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The store in memory closes an earlier run that was left in progress when a new run is created,
/// as it ends a run (Barefoot#890).
/// </summary>
public sealed class InMemoryRunStoreClosesEarlierTests
{
    private static readonly Guid Earlier = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid Mine = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly Guid Request = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static readonly Guid Other = Guid.Parse("44444444-4444-4444-8444-444444444444");

    private static readonly DateTimeOffset Instant = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();



    [Fact]
    public async Task CreateAsync_when_it_closes_an_earlier_run_in_progress_keeps_the_closure_and_gives_every_lease_back()
    {
        HoldEarlier(RunStatus.InProgress);
        _store.SetLookupAttempt(Earlier, Request, new WorkAttempt(Guid.NewGuid(), Instant, ResultSha256: null));
        var closure = Closure(Earlier);

        var id = await _store.CreateAsync(Run(Earlier, closure), CancellationToken.None);

        Assert.Same(closure, Assert.Single(_store.Closures));
        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Earlier, CancellationToken.None));
        Assert.Null((await _store.ReadLookupAttemptAsync(Earlier, Request, CancellationToken.None))!.LeaseExpiresUtc);
        Assert.Equal(id, _store.LastRun!.Id);
    }



    [Fact]
    public async Task CreateAsync_when_the_earlier_run_is_finished_leaves_it_as_it_is_and_keeps_no_closure()
    {
        HoldEarlier(RunStatus.Incomplete);

        await _store.CreateAsync(Run(Earlier, Closure(Earlier)), CancellationToken.None);

        Assert.Empty(_store.Closures);
        Assert.Equal(RunStatus.Incomplete, await _store.ReadStatusAsync(Earlier, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_earlier_run_in_progress_comes_without_a_closure_throws_and_creates_nothing()
    {
        HoldEarlier(RunStatus.InProgress);

        var exception = await Assert.ThrowsAsync<ArgumentException>("run", () => _store.CreateAsync(Run(Earlier, closure: null), CancellationToken.None));

        Assert.Contains(Earlier.ToString(), exception.Message, StringComparison.Ordinal);
        AssertNothingChanged();
    }



    [Fact]
    public async Task CreateAsync_when_the_closure_names_another_run_throws_and_creates_nothing()
    {
        HoldEarlier(RunStatus.InProgress);

        var exception = await Assert.ThrowsAsync<ArgumentException>("run", () => _store.CreateAsync(Run(Earlier, Closure(Other)), CancellationToken.None));

        Assert.Contains(Other.ToString(), exception.Message, StringComparison.Ordinal);
        AssertNothingChanged();
    }



    [Fact]
    public async Task CreateAsync_when_the_closure_lacks_the_outcome_of_a_search_of_the_earlier_run_throws_and_creates_nothing()
    {
        HoldEarlier(RunStatus.InProgress);
        _store.SetWork(Earlier, new RunWork([Mine], [], [WorkStatus.Pending], [new SearchWork(Mine, WorkStatus.Pending)]));

        var exception = await Assert.ThrowsAsync<KeyNotFoundException>(() => _store.CreateAsync(Run(Earlier, Closure(Earlier)), CancellationToken.None));

        Assert.Contains(Mine.ToString(), exception.Message, StringComparison.Ordinal);
        AssertNothingChanged();
    }



    private void HoldEarlier(RunStatus status)
    {
        _store.Hold(new RunState(Earlier, status, LatestLeaseExpiresUtc: null, Instant));
    }



    private void AssertNothingChanged()
    {
        Assert.Empty(_store.Created);
        Assert.Empty(_store.Closures);
        Assert.Equal(Earlier, _store.LastRun!.Id);
        Assert.Equal(RunStatus.InProgress, _store.LastRun.Status);
    }



    private static RunClosure Closure(Guid run)
    {
        return new RunClosure
        {
            RunId = run,
            Status = RunStatus.Failed,
            FinishedUtc = Instant,
            Outcomes = new Dictionary<Guid, RunStatus>(),
        };
    }



    private static NewRun Run(Guid earlier, RunClosure? closure)
    {
        return new NewRun
        {
            Trigger = "schedule",
            StartedUtc = Instant.AddDays(1),
            EarlierRunToClose = earlier,
            EarlierRunClosure = closure,
            Searches = [],
            Expansion = Expander.Expand([]),
        };
    }
}
