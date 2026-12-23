using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The run service hands each operation to the part that owns it. What each part does is tested
/// with that part; these tests show that the right part is reached.
/// </summary>
public sealed class RunServiceTests
{
    private static readonly Guid Unknown = Guid.Parse("60000000-0000-4000-8000-000000000009");

    private static readonly Guid SearchId = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunStarter _starter;

    private readonly RunClaims _claims;

    private readonly RunResults _results;

    private readonly SearchCompletion _completion;

    private readonly RunEnding _ending;

    private readonly RunService _service;



    public RunServiceTests()
    {
        var settings = new InMemorySettings();
        var clock = TestClock.At(Now);

        _starter = new RunStarter
        (
            _store,
            settings,
            clock,
            new RunNotices(new InMemoryRunNoticeStore(), new InMemoryIssueStore())
        );
        _claims = new RunClaims(_store, settings, clock);
        _results = new RunResults(_store, clock);
        _completion = new SearchCompletion
        (
            new InMemoryDigestSource(),
            new InMemoryDigestStore(),
            new TestDigestLinks(),
            new DigestLayout("Example Trips", "for example resorts", MaxRoomsPerResort: 3),
            clock,
            new InMemoryIssueStore()
        );
        _ending = new RunEnding(_store, settings, clock);
        _service = new RunService(_starter, _claims, _results, _completion, _ending);
    }



    [Fact]
    public async Task StartAsync_when_called_creates_a_run()
    {
        var run = await _service.StartAsync(new StartRunRequest("schedule"), CancellationToken.None);

        Assert.Equal(RunStatus.InProgress, run.Status);
        Assert.Single(_store.Created);
    }



    [Fact]
    public async Task ResumeAsync_when_there_is_no_run_to_resume_gives_nothing()
    {
        Assert.Null(await _service.ResumeAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_run_has_no_lookup_left_gives_nothing_and_records_the_claim()
    {
        var run = await _service.StartAsync(new StartRunRequest("schedule"), CancellationToken.None);

        Assert.Null(await _service.ClaimLookupAsync(run.Id, new ClaimRequest("worker-1"), CancellationToken.None));
        Assert.Equal("worker-1", Assert.Single(_store.Claims).Worker);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_run_has_no_flight_set_left_gives_nothing_and_records_the_claim()
    {
        var run = await _service.StartAsync(new StartRunRequest("schedule"), CancellationToken.None);

        Assert.Null(await _service.ClaimFlightSetAsync(run.Id, new ClaimRequest("worker-2"), CancellationToken.None));
        Assert.Equal("worker-2", Assert.Single(_store.Claims).Worker);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_result_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "result",
            () => _service.ReportRoomsAsync(Unknown, Unknown, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_result_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "result",
            () => _service.ReportFlightsAsync(Unknown, Unknown, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task CompleteSearchAsync_when_the_search_is_not_part_of_the_run_is_refused_as_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.CompleteSearchAsync(Unknown, SearchId, CancellationToken.None)
        );

        Assert.Same(RunErrors.SearchNotFound, refused.Code);
    }



    [Fact]
    public async Task AbortAsync_when_the_request_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "request",
            () => _service.AbortAsync(Unknown, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task FinishAsync_when_there_is_no_such_run_is_refused_as_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.FinishAsync(Unknown, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotFound, refused.Code);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("starter", () => new RunService(null!, _claims, _results, _completion, _ending));
        Assert.Throws<ArgumentNullException>("claims", () => new RunService(_starter, null!, _results, _completion, _ending));
        Assert.Throws<ArgumentNullException>("results", () => new RunService(_starter, _claims, null!, _completion, _ending));
        Assert.Throws<ArgumentNullException>("completion", () => new RunService(_starter, _claims, _results, null!, _ending));
        Assert.Throws<ArgumentNullException>("ending", () => new RunService(_starter, _claims, _results, _completion, null!));
    }
}
