using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// An abort keeps what kind of trouble stopped the run, so the Dashboard can give an Editor a
/// plain note instead of the worker's reason (Barefoot#78).
/// </summary>
public sealed class RunEndingAbortKindTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunEnding _ending;



    public RunEndingAbortKindTests()
    {
        _ending = new RunEnding(_store, new InMemorySettings(), TestClock.At(Now));
        _store.Hold(new RunState(RunId, RunStatus.InProgress, Now.AddMinutes(3), LastClaimUtc: null));
    }



    [Theory]
    [InlineData(AbortKind.SiteNotResponding)]
    [InlineData(AbortKind.SiteBlocked)]
    [InlineData(AbortKind.SiteChanged)]
    public async Task AbortAsync_when_the_worker_names_the_kind_keeps_it_with_the_reason(AbortKind kind)
    {
        await _ending.AbortAsync(RunId, new AbortRunRequest("The site answered 429 five times.", kind), CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(("The site answered 429 five times.", kind), (closure.AbortReason, closure.AbortKind));
    }



    [Fact]
    public async Task AbortAsync_when_the_worker_names_no_kind_keeps_none()
    {
        await _ending.AbortAsync(RunId, new AbortRunRequest("The breaker tripped."), CancellationToken.None);

        Assert.Null(Assert.Single(_store.Closures).AbortKind);
    }



    [Fact]
    public async Task AbortAsync_when_the_kind_is_one_this_build_does_not_know_keeps_none()
    {
        await _ending.AbortAsync(RunId, new AbortRunRequest("The breaker tripped.", (AbortKind)99), CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(("The breaker tripped.", (AbortKind?)null), (closure.AbortReason, closure.AbortKind));
    }



    [Fact]
    public async Task FinishAsync_when_the_run_ends_in_the_ordinary_way_keeps_no_kind()
    {
        await _ending.FinishAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(((string?)null, (AbortKind?)null), (closure.AbortReason, closure.AbortKind));
    }
}
