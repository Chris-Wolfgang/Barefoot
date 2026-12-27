using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class ChangedTwiceRunStoreTests
{
    private static readonly Guid Mine = Guid.Parse("44444444-4444-4444-8444-444444444444");

    private static readonly Guid Theirs = Guid.Parse("55555555-5555-4555-8555-555555555555");

    private static readonly Guid Other = Guid.Parse("66666666-6666-4666-8666-666666666666");

    private static readonly DateTimeOffset Instant = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly ChangedTwiceRunStore _store = new();



    [Fact]
    public async Task ReadActiveSearchesAsync_when_the_inner_store_holds_searches_gives_them()
    {
        _store.Inner.Hold(Search(Mine));

        var held = await _store.ReadActiveSearchesAsync(CancellationToken.None);

        Assert.Equal([Mine], held.Select(search => search.SearchId));
    }



    [Fact]
    public async Task ReadLastRunAsync_when_the_inner_store_holds_a_run_gives_it()
    {
        var run = new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null);
        _store.Inner.Hold(run);

        Assert.Same(run, await _store.ReadLastRunAsync(CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_given_a_run_creates_it_in_the_inner_store()
    {
        var run = Run();

        var id = await _store.CreateAsync(run, CancellationToken.None);

        Assert.Equal([run], _store.Inner.Created);
        Assert.Equal(id, _store.Inner.LastRun!.Id);
    }



    [Fact]
    public async Task ReadStatusAsync_when_the_inner_store_holds_the_run_gives_its_status()
    {
        _store.Inner.Hold(new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null));

        Assert.Equal(RunStatus.Incomplete, await _store.ReadStatusAsync(Mine, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_waits_in_the_inner_store_hands_it_out()
    {
        var lookup = Lookup();
        _store.Inner.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Inner.Hold(Mine, lookup);
        var claim = new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5));

        var claimed = await _store.ClaimLookupAsync(claim, CancellationToken.None);

        Assert.Equal(lookup.RequestId, claimed!.RequestId);
        Assert.Equal([claim], _store.Inner.Claims);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_a_flight_set_waits_in_the_inner_store_hands_it_out()
    {
        var flightSet = FlightSet();
        _store.Inner.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Inner.Hold(Mine, flightSet);
        var claim = new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5));

        var claimed = await _store.ClaimFlightSetAsync(claim, CancellationToken.None);

        Assert.Equal(flightSet.FlightSetId, claimed!.FlightSetId);
        Assert.Equal([claim], _store.Inner.Claims);
    }



    [Fact]
    public async Task ReadWorkAsync_when_the_inner_store_has_work_for_the_run_gives_it()
    {
        var work = new RunWork([Mine], [], [WorkStatus.Succeeded], [new SearchWork(Mine, WorkStatus.Succeeded)]);
        _store.Inner.SetWork(Mine, work);

        Assert.Same(work, await _store.ReadWorkAsync(Mine, CancellationToken.None));
    }



    [Fact]
    public async Task CloseAsync_when_given_an_ending_writes_it_to_the_inner_store()
    {
        _store.Inner.Hold(new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null));
        var closure = new RunClosure
        {
            RunId = Mine,
            Status = RunStatus.Incomplete,
            FinishedUtc = Instant,
            Outcomes = new Dictionary<Guid, RunStatus>(),
        };

        await _store.CloseAsync(closure, CancellationToken.None);

        Assert.Equal([closure], _store.Inner.Closures);
    }



    [Fact]
    public async Task ReopenAsync_when_the_inner_store_holds_the_run_puts_it_back_in_progress()
    {
        _store.Inner.Hold(new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null));

        await _store.ReopenAsync(Mine, Instant.AddDays(1), CancellationToken.None);

        Assert.Equal([(Mine, Instant.AddDays(1))], _store.Inner.Reopened);
    }



    [Fact]
    public async Task ReadLookupAttemptAsync_when_the_inner_store_has_an_attempt_gives_it()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.Inner.SetLookupAttempt(Mine, Theirs, attempt);

        Assert.Same(attempt, await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task ReadFlightSetAttemptAsync_when_the_inner_store_has_an_attempt_gives_it()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.Inner.SetFlightSetAttempt(Mine, Theirs, attempt);

        Assert.Same(attempt, await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_inner_store_would_take_the_result_refuses_it_and_stores_nothing()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.Inner.SetLookupAttempt(Mine, Theirs, attempt);

        var isStored = await _store.StoreRoomsAsync(Rooms(), CancellationToken.None);

        Assert.False(isStored);
        Assert.Empty(_store.Inner.StoredRooms);
        Assert.Same(attempt, await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_inner_store_would_take_the_result_refuses_it_and_stores_nothing()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.Inner.SetFlightSetAttempt(Mine, Theirs, attempt);

        var isStored = await _store.StoreFlightsAsync(Flights(), CancellationToken.None);

        Assert.False(isStored);
        Assert.Empty(_store.Inner.StoredFlights);
        Assert.Same(attempt, await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task StoreRoomsAsync_when_the_result_is_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("rooms", () => _store.StoreRoomsAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.StoreRoomsAsync(Rooms(), cancelled.Token));
    }



    [Fact]
    public async Task StoreFlightsAsync_when_the_result_is_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("flights", () => _store.StoreFlightsAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.StoreFlightsAsync(Flights(), cancelled.Token));
    }



    private static ClaimedLookup Lookup()
    {
        return new ClaimedLookup
        (
            Guid.NewGuid(),
            Guid.Empty,
            Instant,
            "RES1",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            2,
            0,
            0
        );
    }



    private static ClaimedFlightSet FlightSet()
    {
        return new ClaimedFlightSet
        (
            Guid.NewGuid(),
            Guid.Empty,
            Instant,
            "RES1",
            "AAA",
            "GGG",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            Cabin.Business,
            2,
            0,
            0
        );
    }



    private static RoomsToStore Rooms()
    {
        return new RoomsToStore
        {
            RunId = Mine,
            RequestId = Theirs,
            Attempt = Other,
            Status = WorkStatus.Succeeded,
            ResultSha256 = "abc",
            CapturedUtc = Instant,
        };
    }



    private static FlightsToStore Flights()
    {
        return new FlightsToStore
        {
            RunId = Mine,
            FlightSetId = Theirs,
            Attempt = Other,
            Status = WorkStatus.Succeeded,
            ResultSha256 = "abc",
            CapturedUtc = Instant,
        };
    }



    private static NewRun Run()
    {
        return new NewRun
        {
            Trigger = "schedule",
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
