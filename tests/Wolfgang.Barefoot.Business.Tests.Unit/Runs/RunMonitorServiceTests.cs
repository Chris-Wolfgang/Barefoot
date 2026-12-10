using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The run monitor service gives the run in flight as the store reads it, and turns each run that is
/// over into its row of the history: how long the worker was at it, and the time per piece of work
/// (Barefoot#117, Barefoot#118).
/// </summary>
public sealed class RunMonitorServiceTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunMonitorStore _store = new();

    private readonly RunMonitorService _service;



    public RunMonitorServiceTests()
    {
        _service = new RunMonitorService(_store);
    }



    [Fact]
    public void Constructor_when_the_store_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new RunMonitorService(null!));
    }



    [Fact]
    public async Task GetCurrentAsync_when_a_run_is_in_progress_gives_it_as_the_store_reads_it()
    {
        Assert.Null(await _service.GetCurrentAsync(CancellationToken.None));

        _store.Current = new RunProgressResponse
        (
            RunId,
            "schedule",
            Now,
            "worker-1",
            Now,
            new WorkProgress(1, 2, 0),
            new WorkProgress(0, 1, 0),
            []
        );

        Assert.Same(_store.Current, await _service.GetCurrentAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ListHistoryAsync_when_no_order_is_named_asks_for_the_latest_first_and_keeps_the_page()
    {
        _store.Hold(Past(finishedAfter: TimeSpan.FromMinutes(30)));

        var page = await _service.ListHistoryAsync(new PageRequest(Size: 10), CancellationToken.None);

        Assert.Equal(new PageQuery(RunLists.Latest, 10, Cursor: null), _store.LastQuery);
        Assert.Equal(RunId, Assert.Single(page.Items).Id);
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Null(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public async Task ListHistoryAsync_when_the_cursor_holds_an_instant_passes_it_on()
    {
        var cursor = Cursor(RunLists.SortValueOf(Now));

        await _service.ListHistoryAsync(new PageRequest(After: cursor.Encode()), CancellationToken.None);

        Assert.Equal(cursor, _store.LastQuery?.Cursor);
    }



    [Theory]
    [InlineData(null, "finished", 25)]
    [InlineData(null, null, 0)]
    [InlineData("not an instant", null, 25)]
    public async Task ListHistoryAsync_when_the_page_is_not_valid_refuses_it(string? sortValue, string? sort, int size)
    {
        var request = new PageRequest(After: sortValue is null ? null : Cursor(sortValue).Encode(), Sort: sort, Size: size);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListHistoryAsync(request, CancellationToken.None));

        Assert.Equal(PageErrors.Malformed, refused.Code);
        Assert.Null(_store.LastQuery);
    }



    [Fact]
    public void HistoryOf_when_the_run_was_never_resumed_counts_from_the_start_to_the_finish()
    {
        var row = RunMonitorService.HistoryOf(Past(finishedAfter: TimeSpan.FromSeconds(90)) with { AbortReason = "The breaker tripped." });

        Assert.Equal
        (
            new RunHistoryResponse
            (
                RunId,
                "schedule",
                Now,
                null,
                RunStatus.Incomplete,
                2,
                new WorkProgress(3, 4, 1),
                new WorkProgress(1, 2, 0),
                5,
                1,
                22.5m,
                "The breaker tripped."
            ),
            row
        );
    }



    [Fact]
    public void HistoryOf_when_the_run_was_resumed_adds_the_time_before_the_resume_and_leaves_out_the_wait()
    {
        var run = Past(finishedAfter: TimeSpan.FromHours(5)) with
        {
            ResumedUtc = Now.AddHours(4),
            WorkedSecondsBeforeResume = 1_200,
        };

        var row = RunMonitorService.HistoryOf(run);

        Assert.Equal(Now.AddHours(4), row.ResumedUtc);
        Assert.Equal(80, row.DurationMinutes);
        Assert.Equal(1_200m, row.SecondsPerLookup);
    }



    [Theory]
    [InlineData(29, 0)]
    [InlineData(30, 1)]
    [InlineData(89, 1)]
    [InlineData(-30, 0)]
    public void HistoryOf_when_the_run_took_seconds_rounds_to_the_nearest_minute_and_never_below_zero(int seconds, int minutes)
    {
        var row = RunMonitorService.HistoryOf(Past(finishedAfter: TimeSpan.FromSeconds(seconds)));

        Assert.Equal(minutes, row.DurationMinutes);
    }



    [Fact]
    public void HistoryOf_when_the_run_never_finished_has_no_duration_and_no_time_per_lookup()
    {
        var row = RunMonitorService.HistoryOf(Past(finishedAfter: null));

        Assert.Null(row.DurationMinutes);
        Assert.Null(row.SecondsPerLookup);
    }



    [Fact]
    public void HistoryOf_when_nothing_was_done_has_a_duration_and_no_time_per_lookup()
    {
        var run = Past(finishedAfter: TimeSpan.FromMinutes(3)) with
        {
            Lookups = new WorkProgress(0, 4, 0),
            FlightSets = new WorkProgress(0, 2, 0),
        };

        var row = RunMonitorService.HistoryOf(run);

        Assert.Equal(3, row.DurationMinutes);
        Assert.Null(row.SecondsPerLookup);
    }



    [Fact]
    public void HistoryOf_when_the_time_per_lookup_has_more_digits_rounds_to_a_tenth_of_a_second()
    {
        var run = Past(finishedAfter: TimeSpan.FromSeconds(100)) with
        {
            Lookups = new WorkProgress(2, 2, 0),
            FlightSets = new WorkProgress(1, 1, 0),
        };

        Assert.Equal(33.3m, RunMonitorService.HistoryOf(run).SecondsPerLookup);
    }



    private static PastRun Past(TimeSpan? finishedAfter)
    {
        return new PastRun
        (
            RunId,
            "schedule",
            RunStatus.Incomplete,
            Now,
            ResumedUtc: null,
            Now + finishedAfter,
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(3, 4, 1),
            new WorkProgress(1, 2, 0),
            SentDigestCount: 5,
            FailedDigestCount: 1
        );
    }



    private static PageCursor Cursor(string sortValue)
    {
        return new PageCursor
        {
            Sort = RunLists.Latest.Text,
            IsBefore = false,
            SortValue = sortValue,
            RowId = RunId,
            FirstItemIndex = 25,
            TotalCount = 30,
        };
    }
}
