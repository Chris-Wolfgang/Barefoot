using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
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
        Assert.Throws<ArgumentNullException>("search", () => _store.Hold((ActiveSearch)null!));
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
    public async Task ReadStatusAsync_when_the_run_is_the_last_run_gives_its_status_and_otherwise_nothing()
    {
        Assert.Null(await _store.ReadStatusAsync(Mine, CancellationToken.None));

        _store.LastRun = new RunState(Mine, RunStatus.Incomplete, LatestLeaseExpiresUtc: null);

        Assert.Equal(RunStatus.Incomplete, await _store.ReadStatusAsync(Mine, CancellationToken.None));
        Assert.Null(await _store.ReadStatusAsync(Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_lookups_wait_hands_them_out_in_order_with_a_new_attempt_and_the_lease()
    {
        var first = Lookup("RES1");
        var second = Lookup("RES2");
        _store.Hold(first);
        _store.Hold(second);
        var claim = new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5));

        var one = await _store.ClaimLookupAsync(claim, CancellationToken.None);
        var two = await _store.ClaimLookupAsync(claim, CancellationToken.None);
        var none = await _store.ClaimLookupAsync(claim, CancellationToken.None);

        Assert.NotNull(one);
        Assert.NotNull(two);
        Assert.Equal(first with { Attempt = one.Attempt, LeaseExpiresUtc = Instant.AddMinutes(5) }, one);
        Assert.Equal("RES2", two.ResortCode);
        Assert.NotEqual(Guid.Empty, one.Attempt);
        Assert.NotEqual(one.Attempt, two.Attempt);
        Assert.Null(none);
        Assert.Equal([claim, claim, claim], _store.Claims);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_claim_is_null_throws_and_so_does_Hold_for_a_null_lookup()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => _store.ClaimLookupAsync(null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("lookup", () => _store.Hold((ClaimedLookup)null!));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_flight_sets_wait_hands_them_out_in_order_with_a_new_attempt_and_the_lease()
    {
        var first = Flights("AAA");
        var second = Flights("BBB");
        _store.Hold(first);
        _store.Hold(second);
        var claim = new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5));

        var one = await _store.ClaimFlightSetAsync(claim, CancellationToken.None);
        var two = await _store.ClaimFlightSetAsync(claim, CancellationToken.None);
        var none = await _store.ClaimFlightSetAsync(claim, CancellationToken.None);

        Assert.NotNull(one);
        Assert.NotNull(two);
        Assert.Equal(first with { Attempt = one.Attempt, LeaseExpiresUtc = Instant.AddMinutes(5) }, one);
        Assert.Equal("BBB", two.DepartureAirportCode);
        Assert.NotEqual(Guid.Empty, one.Attempt);
        Assert.NotEqual(one.Attempt, two.Attempt);
        Assert.Null(none);
        Assert.Equal([claim, claim, claim], _store.Claims);
        Assert.Null(await _store.ClaimLookupAsync(claim, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_claim_is_null_throws_and_so_does_Hold_for_a_null_flight_set()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => _store.ClaimFlightSetAsync(null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("flightSet", () => _store.Hold((ClaimedFlightSet)null!));
    }



    [Fact]
    public async Task ReadWorkAsync_when_no_work_was_set_gives_none_and_otherwise_what_was_set()
    {
        var empty = await _store.ReadWorkAsync(Mine, CancellationToken.None);
        var work = new RunWork([Mine], [Theirs], [WorkStatus.Succeeded], [new SearchWork(Mine, WorkStatus.Succeeded)]);
        _store.Work = work;

        Assert.Empty(empty.CoveredSearchIds);
        Assert.Empty(empty.SkippedSearchIds);
        Assert.Empty(empty.Work);
        Assert.Empty(empty.Wanted);
        Assert.Same(work, await _store.ReadWorkAsync(Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_the_last_run_keeps_the_ending_and_gives_the_last_run_its_status()
    {
        _store.LastRun = new RunState(Mine, RunStatus.InProgress, Instant);
        var closure = Closure(Mine, RunStatus.Incomplete);

        await _store.CloseAsync(closure, CancellationToken.None);

        Assert.Equal([closure], _store.Closures);
        Assert.Equal(new RunState(Mine, RunStatus.Incomplete, LatestLeaseExpiresUtc: null), _store.LastRun);
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_not_the_last_run_keeps_the_ending_and_leaves_the_last_run()
    {
        var last = new RunState(Mine, RunStatus.InProgress, Instant);
        _store.LastRun = last;

        await _store.CloseAsync(Closure(Theirs, RunStatus.Failed), CancellationToken.None);

        Assert.Single(_store.Closures);
        Assert.Same(last, _store.LastRun);
    }



    [Fact]
    public async Task CloseAsync_when_there_is_no_last_run_or_the_ending_is_null_changes_no_run()
    {
        await _store.CloseAsync(Closure(Mine, RunStatus.Failed), CancellationToken.None);

        Assert.Null(_store.LastRun);
        await Assert.ThrowsAsync<ArgumentNullException>("closure", () => _store.CloseAsync(null!, CancellationToken.None));
        Assert.Single(_store.Closures);
    }



    [Fact]
    public async Task ReopenAsync_when_the_run_is_the_last_run_puts_it_back_in_progress_and_otherwise_only_notes_it()
    {
        _store.LastRun = new RunState(Mine, RunStatus.Incomplete, Instant);

        await _store.ReopenAsync(Theirs, Instant, CancellationToken.None);
        var untouched = _store.LastRun;
        await _store.ReopenAsync(Mine, Instant.AddDays(1), CancellationToken.None);

        Assert.Equal(new RunState(Mine, RunStatus.Incomplete, Instant), untouched);
        Assert.Equal(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null), _store.LastRun);
        Assert.Equal([(Theirs, Instant), (Mine, Instant.AddDays(1))], _store.Reopened);
    }



    [Fact]
    public async Task ReopenAsync_when_there_is_no_last_run_only_notes_the_call()
    {
        await _store.ReopenAsync(Mine, Instant, CancellationToken.None);

        Assert.Null(_store.LastRun);
        Assert.Single(_store.Reopened);
    }



    [Fact]
    public async Task ReadLookupAttemptAsync_when_nothing_was_set_gives_null_and_otherwise_what_was_set()
    {
        var none = await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None);
        var attempt = new WorkAttempt(Mine, Instant, ResultSha256: null);
        _store.LookupAttempt = attempt;

        Assert.Null(none);
        Assert.Same(attempt, await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task StoreRoomsAsync_when_given_a_result_keeps_it_and_the_attempt_carries_its_hash_and_no_lease()
    {
        _store.LookupAttempt = new WorkAttempt(Mine, Instant, ResultSha256: null);
        var rooms = Rooms("abc");

        await _store.StoreRoomsAsync(rooms, CancellationToken.None);

        Assert.Equal([rooms], _store.StoredRooms);
        Assert.Equal(new WorkAttempt(Mine, LeaseExpiresUtc: null, "abc"), _store.LookupAttempt);
    }



    [Fact]
    public async Task StoreRoomsAsync_when_no_attempt_was_set_or_the_result_is_null_keeps_only_real_results()
    {
        await _store.StoreRoomsAsync(Rooms("abc"), CancellationToken.None);

        Assert.Equal(new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, "abc"), _store.LookupAttempt);
        await Assert.ThrowsAsync<ArgumentNullException>("rooms", () => _store.StoreRoomsAsync(null!, CancellationToken.None));
        Assert.Single(_store.StoredRooms);
    }



    [Fact]
    public async Task ReadFlightSetAttemptAsync_when_nothing_was_set_gives_null_and_otherwise_what_was_set()
    {
        var none = await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None);
        var attempt = new WorkAttempt(Mine, Instant, ResultSha256: null);
        _store.FlightSetAttempt = attempt;

        Assert.Null(none);
        Assert.Same(attempt, await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task StoreFlightsAsync_when_given_a_result_keeps_it_and_the_attempt_carries_its_hash_and_no_lease()
    {
        _store.FlightSetAttempt = new WorkAttempt(Mine, Instant, ResultSha256: null);
        var flights = FlightsResult("abc");

        await _store.StoreFlightsAsync(flights, CancellationToken.None);

        Assert.Equal([flights], _store.StoredFlights);
        Assert.Equal(new WorkAttempt(Mine, LeaseExpiresUtc: null, "abc"), _store.FlightSetAttempt);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task StoreFlightsAsync_when_no_attempt_was_set_or_the_result_is_null_keeps_only_real_results()
    {
        await _store.StoreFlightsAsync(FlightsResult("abc"), CancellationToken.None);

        Assert.Equal(new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, "abc"), _store.FlightSetAttempt);
        await Assert.ThrowsAsync<ArgumentNullException>("flights", () => _store.StoreFlightsAsync(null!, CancellationToken.None));
        Assert.Single(_store.StoredFlights);
    }



    [Fact]
    public async Task Calls_when_cancelled_throw_and_change_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadActiveSearchesAsync(cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadLastRunAsync(cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.CreateAsync(Run("schedule"), cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadStatusAsync(Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.ClaimLookupAsync(new WorkClaim(Mine, "worker-1", Instant, Instant), cancelled.Token)
        );
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.ClaimFlightSetAsync(new WorkClaim(Mine, "worker-1", Instant, Instant), cancelled.Token)
        );
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadWorkAsync(Mine, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.CloseAsync(Closure(Mine, RunStatus.Failed), cancelled.Token)
        );
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReopenAsync(Mine, Instant, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.ReadLookupAttemptAsync(Mine, Theirs, cancelled.Token)
        );
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.StoreRoomsAsync(Rooms("abc"), cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.ReadFlightSetAttemptAsync(Mine, Theirs, cancelled.Token)
        );
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.StoreFlightsAsync(FlightsResult("abc"), cancelled.Token)
        );
        Assert.Empty(_store.StoredFlights);
        Assert.Null(_store.FlightSetAttempt);
        Assert.Empty(_store.StoredRooms);
        Assert.Null(_store.LookupAttempt);
        Assert.Empty(_store.Reopened);
        Assert.Empty(_store.Closures);
        Assert.Empty(_store.Claims);
        Assert.Empty(_store.Created);
        Assert.Null(_store.LastRun);
    }



    private static ClaimedLookup Lookup(string resortCode)
    {
        return new ClaimedLookup
        (
            Guid.NewGuid(),
            Guid.Empty,
            Instant,
            resortCode,
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            2,
            0,
            0
        );
    }



    private static ClaimedFlightSet Flights(string departureCode)
    {
        return new ClaimedFlightSet
        (
            Guid.NewGuid(),
            Guid.Empty,
            Instant,
            "RES1",
            departureCode,
            "GGG",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            Cabin.Business,
            2,
            0,
            0
        );
    }



    private static FlightsToStore FlightsResult(string hash)
    {
        return new FlightsToStore
        {
            RunId = Mine,
            FlightSetId = Theirs,
            Status = WorkStatus.Succeeded,
            ResultSha256 = hash,
            CapturedUtc = Instant,
        };
    }



    private static RoomsToStore Rooms(string hash)
    {
        return new RoomsToStore
        {
            RunId = Mine,
            RequestId = Theirs,
            Status = WorkStatus.Succeeded,
            ResultSha256 = hash,
            CapturedUtc = Instant,
        };
    }



    private static RunClosure Closure(Guid run, RunStatus status)
    {
        return new RunClosure
        {
            RunId = run,
            Status = status,
            FinishedUtc = Instant,
            Outcomes = new Dictionary<Guid, RunStatus>(),
        };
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
