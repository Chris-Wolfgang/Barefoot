using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A run that is finished or aborted ends as Complete, Incomplete or Failed, and so does each
/// search in it; a failed lookup counts against every search that wanted it (Barefoot#80).
/// </summary>
public sealed class RunEndingTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly Guid OtherRunId = Guid.Parse("263d4e5f-6778-4819-9dab-4c5d6e7f8091");

    private static readonly Guid Mine = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid Theirs = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly Guid Skipped = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly RunEnding _ending;



    public RunEndingTests()
    {
        _ending = new RunEnding(_store, _settings, TestClock.At(Now));
        _store.Hold(new RunState(RunId, RunStatus.InProgress, Now.AddMinutes(3), LastClaimUtc: null));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.Create();

        Assert.Throws<ArgumentNullException>("store", () => new RunEnding(null!, _settings, clock));
        Assert.Throws<ArgumentNullException>("settings", () => new RunEnding(_store, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new RunEnding(_store, _settings, null!));
    }



    [Fact]
    public async Task FinishAsync_when_every_lookup_is_done_ends_the_run_and_its_searches_as_Complete()
    {
        _store.SetWork
        (
            RunId,
            new RunWork
            (
                [Mine, Theirs],
                [],
                [WorkStatus.Succeeded, WorkStatus.NotAvailable],
                [new SearchWork(Mine, WorkStatus.Succeeded), new SearchWork(Theirs, WorkStatus.Succeeded), new SearchWork(Theirs, WorkStatus.NotAvailable)]
            )
        );

        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(RunId, closure.RunId);
        Assert.Equal(RunStatus.Complete, closure.Status);
        Assert.Equal(Now, closure.FinishedUtc);
        Assert.Null(closure.AbortReason);
        Assert.Equal(2, closure.Outcomes.Count);
        Assert.Equal(RunStatus.Complete, closure.Outcomes[Mine]);
        Assert.Equal(RunStatus.Complete, closure.Outcomes[Theirs]);
        Assert.Equal(RunId, response.Id);
        Assert.Equal(RunStatus.Complete, response.Status);
        Assert.Equal([Mine, Theirs], response.SearchIds);
    }



    [Fact]
    public async Task FinishAsync_when_a_shared_lookup_failed_counts_it_against_every_search_that_wanted_it()
    {
        _store.SetWork
        (
            RunId,
            new RunWork
            (
                [Mine, Theirs],
                [],
                [WorkStatus.Failed, WorkStatus.Succeeded],
                [new SearchWork(Mine, WorkStatus.Failed), new SearchWork(Theirs, WorkStatus.Failed), new SearchWork(Theirs, WorkStatus.Succeeded)]
            )
        );

        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(RunStatus.Incomplete, closure.Status);
        Assert.Equal(RunStatus.Failed, closure.Outcomes[Mine]);
        Assert.Equal(RunStatus.Incomplete, closure.Outcomes[Theirs]);
        Assert.Equal(RunStatus.Incomplete, response.Status);
    }



    [Fact]
    public async Task FinishAsync_when_nothing_was_done_ends_as_Failed_and_never_stays_in_progress()
    {
        _store.SetWork(RunId, new RunWork([Mine], [], [WorkStatus.Pending], [new SearchWork(Mine, WorkStatus.Pending)]));

        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        Assert.Equal(RunStatus.Failed, response.Status);
        Assert.Equal(RunStatus.Failed, Assert.Single(_store.Closures).Outcomes[Mine]);
        Assert.Equal(RunStatus.Failed, _store.LastRun!.Status);
    }



    [Fact]
    public async Task FinishAsync_when_the_run_has_no_work_at_all_ends_as_Failed()
    {
        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(RunStatus.Failed, closure.Status);
        Assert.Empty(closure.Outcomes);
        Assert.Empty(response.SearchIds);
    }



    [Fact]
    public async Task FinishAsync_when_a_search_was_left_out_ends_that_search_as_Failed_and_does_not_answer_with_it()
    {
        _store.SetWork
        (
            RunId,
            new RunWork
            (
                [Mine],
                [Skipped],
                [WorkStatus.Succeeded],
                [new SearchWork(Mine, WorkStatus.Succeeded)]
            )
        );

        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(RunStatus.Complete, closure.Status);
        Assert.Equal(RunStatus.Complete, closure.Outcomes[Mine]);
        Assert.Equal(RunStatus.Failed, closure.Outcomes[Skipped]);
        Assert.Equal([Mine], response.SearchIds);
    }



    [Fact]
    public async Task FinishAsync_when_a_covered_search_wants_nothing_ends_that_search_as_Failed()
    {
        _store.SetWork(RunId, new RunWork([Mine, Theirs], [], [WorkStatus.Succeeded], [new SearchWork(Mine, WorkStatus.Succeeded)]));

        await _ending.FinishAsync(RunId, CancellationToken.None);

        Assert.Equal(RunStatus.Failed, Assert.Single(_store.Closures).Outcomes[Theirs]);
    }



    [Fact]
    public async Task FinishAsync_when_answering_hands_back_the_politeness_values()
    {
        _settings.Set(RunSettings.PolitenessDelayMs, 4000);
        _settings.Set(RunSettings.PolitenessJitterMs, 100);

        var response = await _ending.FinishAsync(RunId, CancellationToken.None);

        Assert.Equal(new WorkerSettings(4000, 100), response.Worker);
    }



    [Fact]
    public async Task FinishAsync_when_there_is_no_such_run_is_refused_and_ends_nothing()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _ending.FinishAsync(OtherRunId, CancellationToken.None));

        Assert.Same(RunErrors.NotFound, exception.Code);
        Assert.Contains(OtherRunId.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Closures);
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task FinishAsync_when_the_run_is_already_finished_is_refused_and_ends_nothing(RunStatus status)
    {
        _store.Hold(new RunState(RunId, status, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _ending.FinishAsync(RunId, CancellationToken.None));

        Assert.Same(RunErrors.NotInProgress, exception.Code);
        Assert.Contains(RunId.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Closures);
    }



    [Fact]
    public async Task AbortAsync_when_some_work_was_done_ends_the_run_as_Incomplete_with_the_reason()
    {
        _store.SetWork
        (
            RunId,
            new RunWork
            (
                [Mine, Theirs],
                [],
                [WorkStatus.Succeeded, WorkStatus.Pending],
                [new SearchWork(Mine, WorkStatus.Succeeded), new SearchWork(Theirs, WorkStatus.Pending)]
            )
        );

        await _ending.AbortAsync(RunId, new AbortRunRequest("  The site refused five lookups in a row. "), CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Equal(RunId, closure.RunId);
        Assert.Equal(RunStatus.Incomplete, closure.Status);
        Assert.Equal(Now, closure.FinishedUtc);
        Assert.Equal("The site refused five lookups in a row.", closure.AbortReason);
        Assert.Equal(RunStatus.Complete, closure.Outcomes[Mine]);
        Assert.Equal(RunStatus.Failed, closure.Outcomes[Theirs]);
    }



    [Fact]
    public async Task AbortAsync_when_the_reason_is_longer_than_is_stored_cuts_it()
    {
        var reason = new string('r', RunText.MaxAbortReasonLength + 1);

        await _ending.AbortAsync(RunId, new AbortRunRequest(reason), CancellationToken.None);

        Assert.Equal(new string('r', 500), Assert.Single(_store.Closures).AbortReason);
    }



    [Fact]
    public async Task AbortAsync_when_nothing_was_done_ends_the_run_as_Failed()
    {
        _store.SetWork(RunId, new RunWork([Mine], [], [WorkStatus.Pending], [new SearchWork(Mine, WorkStatus.Pending)]));

        await _ending.AbortAsync(RunId, new AbortRunRequest("The breaker tripped."), CancellationToken.None);

        Assert.Equal(RunStatus.Failed, Assert.Single(_store.Closures).Status);
    }



    [Fact]
    public async Task AbortAsync_when_the_run_is_unknown_or_finished_is_refused_and_ends_nothing()
    {
        var request = new AbortRunRequest("The breaker tripped.");

        var unknown = await Assert.ThrowsAsync<ErrorCodeException>(() => _ending.AbortAsync(OtherRunId, request, CancellationToken.None));
        _store.Hold(new RunState(RunId, RunStatus.Incomplete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        var finished = await Assert.ThrowsAsync<ErrorCodeException>(() => _ending.AbortAsync(RunId, request, CancellationToken.None));

        Assert.Same(RunErrors.NotFound, unknown.Code);
        Assert.Same(RunErrors.NotInProgress, finished.Code);
        Assert.Empty(_store.Closures);
    }



    [Fact]
    public async Task AbortAsync_when_the_request_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => _ending.AbortAsync(RunId, null!, CancellationToken.None));
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task AbortAsync_when_no_reason_is_given_throws_and_ends_nothing(string reason)
    {
        await Assert.ThrowsAsync<ArgumentException>
        (
            "request",
            () => _ending.AbortAsync(RunId, new AbortRunRequest(reason), CancellationToken.None)
        );

        Assert.Empty(_store.Closures);
    }
}
