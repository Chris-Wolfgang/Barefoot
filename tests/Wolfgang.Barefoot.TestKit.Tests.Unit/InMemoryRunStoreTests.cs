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

    private static readonly Guid Other = Guid.Parse("33333333-3333-4333-8333-333333333333");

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
    public async Task Hold_when_given_runs_makes_the_one_added_last_the_last_run_and_keeps_the_others_known()
    {
        var mine = new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null);
        var theirs = new RunState(Theirs, RunStatus.Complete, LatestLeaseExpiresUtc: null, LastClaimUtc: null);
        _store.Hold(mine);
        _store.Hold(theirs);

        Assert.Same(theirs, await _store.ReadLastRunAsync(CancellationToken.None));
        Assert.Same(theirs, _store.LastRun);
        Assert.Equal(RunStatus.Incomplete, await _store.ReadStatusAsync(Mine, CancellationToken.None));
        Assert.Equal(RunStatus.Complete, await _store.ReadStatusAsync(Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadStatusAsync(Other, CancellationToken.None));
    }



    [Fact]
    public async Task Hold_when_the_run_is_held_already_replaces_it()
    {
        _store.Hold(new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null));
        _store.Hold(new RunState(Theirs, RunStatus.InProgress, Instant, LastClaimUtc: null));

        _store.Hold(new RunState(Mine, RunStatus.Failed, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        Assert.Equal(new RunState(Mine, RunStatus.Failed, LatestLeaseExpiresUtc: null, LastClaimUtc: null), _store.LastRun);
        Assert.Equal(RunStatus.InProgress, await _store.ReadStatusAsync(Theirs, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("run", () => _store.Hold((RunState)null!));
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
        Assert.Equal(new RunState(secondId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null), _store.LastRun);
        Assert.Equal(RunStatus.InProgress, await _store.ReadStatusAsync(firstId, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_the_run_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("run", () => _store.CreateAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_it_names_an_earlier_run_in_progress_ends_that_run_as_failed()
    {
        _store.Hold(new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null));
        var closure = new RunClosure
        {
            RunId = Mine,
            Status = RunStatus.Failed,
            FinishedUtc = Instant,
            Outcomes = new Dictionary<Guid, RunStatus>(),
        };

        var id = await _store.CreateAsync(Run("schedule") with { EarlierRunToClose = Mine, EarlierRunClosure = closure }, CancellationToken.None);

        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Mine, CancellationToken.None));
        Assert.Equal(id, _store.LastRun!.Id);
    }



    [Fact]
    public async Task CreateAsync_when_it_names_an_earlier_run_that_is_finished_leaves_that_run_as_it_is()
    {
        var finished = new RunState(Mine, RunStatus.Failed, LatestLeaseExpiresUtc: null, LastClaimUtc: null);
        _store.Hold(finished);

        await _store.CreateAsync(Run("schedule") with { EarlierRunToClose = Mine }, CancellationToken.None);

        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Mine, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_it_names_an_earlier_run_the_store_does_not_know_throws_and_creates_nothing()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => _store.CreateAsync(Run("schedule") with { EarlierRunToClose = Other }, CancellationToken.None)
        );

        Assert.Contains(Other.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Created);
        Assert.Null(_store.LastRun);
    }



    [Fact]
    public async Task CreateAsync_when_given_a_run_reads_its_work_back_as_waiting()
    {
        var request = new LookupKey(Theirs, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 17), 2, 0, 0);
        var flights = new FlightSetKey(Mine, Theirs, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 17), Cabin.Business, 2, 0, 0);
        var run = Run("schedule") with
        {
            Searches =
            [
                new NewRunSearch(Theirs, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10), SkipReason: null),
                new NewRunSearch(Other, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10), "Every resort is offline."),
                new NewRunSearch(Mine, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 10), SkipReason: null),
            ],
            Expansion = new Expansion
            (
                [new PlannedRequest(request, 50)],
                [flights],
                [new PlannedItem(Mine, request, Cabin.Business, [flights]), new PlannedItem(Theirs, request, Cabin: null, [])]
            ),
        };

        var id = await _store.CreateAsync(run, CancellationToken.None);
        var work = await _store.ReadWorkAsync(id, CancellationToken.None);

        Assert.Equal([Mine, Theirs], work.CoveredSearchIds);
        Assert.Equal([Other], work.SkippedSearchIds);
        Assert.Equal([WorkStatus.Pending, WorkStatus.Pending], work.Work);
        Assert.Equal
        (
            [new SearchWork(Mine, WorkStatus.Pending), new SearchWork(Mine, WorkStatus.Pending), new SearchWork(Theirs, WorkStatus.Pending)],
            work.Wanted
        );
    }



    [Fact]
    public async Task ClaimLookupAsync_when_lookups_wait_hands_out_those_of_the_run_in_order_with_a_new_attempt_and_the_lease()
    {
        var first = Lookup("RES1");
        var second = Lookup("RES2");
        var foreign = Lookup("RES3");
        _store.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(new RunState(Theirs, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(Theirs, foreign);
        _store.Hold(Mine, first);
        _store.Hold(Mine, second);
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
        Assert.Equal("RES3", (await _store.ClaimLookupAsync(claim with { RunId = Theirs }, CancellationToken.None))!.ResortCode);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_is_claimed_sets_the_attempt_a_later_read_reports()
    {
        var lookup = Lookup("RES1");
        _store.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(Mine, lookup);
        var waiting = await _store.ReadLookupAttemptAsync(Mine, lookup.RequestId, CancellationToken.None);

        var claimed = await _store.ClaimLookupAsync(new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5)), CancellationToken.None);

        Assert.Equal(new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, ResultSha256: null), waiting);
        Assert.Equal
        (
            new WorkAttempt(claimed!.Attempt, Instant.AddMinutes(5), ResultSha256: null),
            await _store.ReadLookupAttemptAsync(Mine, lookup.RequestId, CancellationToken.None)
        );
        Assert.Null(await _store.ReadLookupAttemptAsync(Theirs, lookup.RequestId, CancellationToken.None));
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Mine, lookup.RequestId, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_run_is_not_known_throws_and_keeps_no_claim()
    {
        _store.Hold(Mine, Lookup("RES1"));
        var claim = new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.ClaimLookupAsync(claim, CancellationToken.None));

        Assert.Contains(Mine.ToString(), exception.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _store.ClaimFlightSetAsync(claim, CancellationToken.None));
        Assert.Empty(_store.Claims);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_claim_is_null_throws_and_so_does_Hold_for_a_null_lookup()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => _store.ClaimLookupAsync(null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("lookup", () => _store.Hold(Mine, (ClaimedLookup)null!));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_flight_sets_wait_hands_out_those_of_the_run_in_order_with_a_new_attempt_and_the_lease()
    {
        var first = Flights("AAA");
        var second = Flights("BBB");
        var foreign = Flights("CCC");
        _store.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(new RunState(Theirs, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(Theirs, foreign);
        _store.Hold(Mine, first);
        _store.Hold(Mine, second);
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
        Assert.Equal("CCC", (await _store.ClaimFlightSetAsync(claim with { RunId = Theirs }, CancellationToken.None))!.DepartureAirportCode);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_a_flight_set_is_claimed_sets_the_attempt_a_later_read_reports()
    {
        var flights = Flights("AAA");
        _store.Hold(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(Mine, flights);
        var waiting = await _store.ReadFlightSetAttemptAsync(Mine, flights.FlightSetId, CancellationToken.None);

        var claimed = await _store.ClaimFlightSetAsync(new WorkClaim(Mine, "worker-1", Instant, Instant.AddMinutes(5)), CancellationToken.None);

        Assert.Equal(new WorkAttempt(Attempt: null, LeaseExpiresUtc: null, ResultSha256: null), waiting);
        Assert.Equal
        (
            new WorkAttempt(claimed!.Attempt, Instant.AddMinutes(5), ResultSha256: null),
            await _store.ReadFlightSetAttemptAsync(Mine, flights.FlightSetId, CancellationToken.None)
        );
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Theirs, flights.FlightSetId, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Mine, flights.FlightSetId, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_claim_is_null_throws_and_so_does_Hold_for_a_null_flight_set()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => _store.ClaimFlightSetAsync(null!, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("flightSet", () => _store.Hold(Mine, (ClaimedFlightSet)null!));
    }



    [Fact]
    public async Task ReadWorkAsync_when_work_was_set_gives_it_for_that_run_and_none_for_any_other()
    {
        var work = new RunWork([Mine], [Theirs], [WorkStatus.Succeeded], [new SearchWork(Mine, WorkStatus.Succeeded)]);
        _store.SetWork(Mine, work);

        var other = await _store.ReadWorkAsync(Theirs, CancellationToken.None);

        Assert.Same(work, await _store.ReadWorkAsync(Mine, CancellationToken.None));
        Assert.Empty(other.CoveredSearchIds);
        Assert.Empty(other.SkippedSearchIds);
        Assert.Empty(other.Work);
        Assert.Empty(other.Wanted);
        Assert.Throws<ArgumentNullException>("work", () => _store.SetWork(Mine, null!));
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_known_keeps_the_ending_gives_the_run_its_status_and_gives_back_its_leases()
    {
        _store.Hold(new RunState(Theirs, RunStatus.InProgress, Instant, LastClaimUtc: null));
        _store.Hold(new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null));
        _store.SetLookupAttempt(Mine, Other, new WorkAttempt(Theirs, Instant, "abc"));
        _store.SetFlightSetAttempt(Mine, Other, new WorkAttempt(Theirs, Instant, ResultSha256: null));
        _store.SetLookupAttempt(Theirs, Other, new WorkAttempt(Mine, Instant, ResultSha256: null));
        _store.SetFlightSetAttempt(Theirs, Other, new WorkAttempt(Mine, Instant, ResultSha256: null));
        var closure = Closure(Mine, RunStatus.Incomplete);

        await _store.CloseAsync(closure, CancellationToken.None);

        Assert.Equal([closure], _store.Closures);
        Assert.Equal(new RunState(Mine, RunStatus.Incomplete, LatestLeaseExpiresUtc: null, LastClaimUtc: null), _store.LastRun);
        Assert.Equal(RunStatus.InProgress, await _store.ReadStatusAsync(Theirs, CancellationToken.None));
        Assert.Equal(new WorkAttempt(Theirs, LeaseExpiresUtc: null, "abc"), await _store.ReadLookupAttemptAsync(Mine, Other, CancellationToken.None));
        Assert.Equal(new WorkAttempt(Theirs, LeaseExpiresUtc: null, ResultSha256: null), await _store.ReadFlightSetAttemptAsync(Mine, Other, CancellationToken.None));
        Assert.Equal(new WorkAttempt(Mine, Instant, ResultSha256: null), await _store.ReadLookupAttemptAsync(Theirs, Other, CancellationToken.None));
        Assert.Equal(new WorkAttempt(Mine, Instant, ResultSha256: null), await _store.ReadFlightSetAttemptAsync(Theirs, Other, CancellationToken.None));
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_not_the_last_run_ends_that_run_and_leaves_the_last_run()
    {
        var last = new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null);
        _store.Hold(new RunState(Theirs, RunStatus.InProgress, Instant, LastClaimUtc: null));
        _store.Hold(last);

        await _store.CloseAsync(Closure(Theirs, RunStatus.Failed), CancellationToken.None);

        Assert.Single(_store.Closures);
        Assert.Same(last, _store.LastRun);
        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_not_known_or_the_ending_is_null_throws_and_writes_nothing()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => _store.CloseAsync(Closure(Mine, RunStatus.Failed), CancellationToken.None)
        );

        Assert.Contains(Mine.ToString(), exception.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentNullException>("closure", () => _store.CloseAsync(null!, CancellationToken.None));
        Assert.Null(_store.LastRun);
        Assert.Empty(_store.Closures);
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CloseAsync_when_the_ending_misses_a_search_the_run_covers_or_skips_throws_and_writes_nothing(bool missesTheSkipped)
    {
        var running = new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null);
        _store.Hold(running);
        _store.SetWork(Mine, new RunWork([Theirs], [Other], [], []));
        var closure = Closure(Mine, RunStatus.Complete) with
        {
            Outcomes = new Dictionary<Guid, RunStatus> { [missesTheSkipped ? Theirs : Other] = RunStatus.Complete },
        };

        var exception = await Assert.ThrowsAsync<KeyNotFoundException>(() => _store.CloseAsync(closure, CancellationToken.None));

        Assert.Contains((missesTheSkipped ? Other : Theirs).ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Closures);
        Assert.Same(running, _store.LastRun);
    }



    [Fact]
    public async Task CloseAsync_when_the_ending_has_an_outcome_for_every_search_of_the_run_writes_it()
    {
        _store.Hold(new RunState(Mine, RunStatus.InProgress, Instant, LastClaimUtc: null));
        _store.SetWork(Mine, new RunWork([Theirs], [Other], [], []));
        var closure = Closure(Mine, RunStatus.Complete) with
        {
            Outcomes = new Dictionary<Guid, RunStatus> { [Theirs] = RunStatus.Complete, [Other] = RunStatus.Complete },
        };

        await _store.CloseAsync(closure, CancellationToken.None);

        Assert.Equal([closure], _store.Closures);
    }



    [Fact]
    public async Task ReopenAsync_when_the_run_is_known_puts_it_back_in_progress_and_gives_back_its_leases()
    {
        _store.Hold(new RunState(Theirs, RunStatus.Failed, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null));
        _store.SetLookupAttempt(Mine, Other, new WorkAttempt(Theirs, Instant, ResultSha256: null));
        _store.SetFlightSetAttempt(Mine, Other, new WorkAttempt(Theirs, Instant, "abc"));

        await _store.ReopenAsync(Mine, Instant.AddDays(1), CancellationToken.None);

        Assert.Equal(new RunState(Mine, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null), _store.LastRun);
        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Theirs, CancellationToken.None));
        Assert.Equal([(Mine, Instant.AddDays(1))], _store.Reopened);
        Assert.Equal(new WorkAttempt(Theirs, LeaseExpiresUtc: null, ResultSha256: null), await _store.ReadLookupAttemptAsync(Mine, Other, CancellationToken.None));
        Assert.Equal(new WorkAttempt(Theirs, LeaseExpiresUtc: null, "abc"), await _store.ReadFlightSetAttemptAsync(Mine, Other, CancellationToken.None));
    }



    [Fact]
    public async Task ReopenAsync_when_the_run_is_not_known_throws_and_notes_nothing()
    {
        _store.Hold(new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => _store.ReopenAsync(Theirs, Instant, CancellationToken.None)
        );

        Assert.Contains(Theirs.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Equal(new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null), _store.LastRun);
        Assert.Empty(_store.Reopened);
    }



    [Fact]
    public async Task ReadLookupAttemptAsync_when_an_attempt_was_set_gives_it_for_that_run_and_lookup_only()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.SetLookupAttempt(Mine, Theirs, attempt);

        Assert.Same(attempt, await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Theirs, Mine, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Mine, Other, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Other, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("attempt", () => _store.SetLookupAttempt(Mine, Theirs, null!));
    }



    [Fact]
    public async Task StoreRoomsAsync_when_given_a_result_keeps_it_and_the_attempt_carries_its_hash_and_no_lease()
    {
        _store.SetLookupAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));
        var rooms = Rooms("abc");

        var isStored = await _store.StoreRoomsAsync(rooms, CancellationToken.None);

        Assert.True(isStored);
        Assert.Equal([rooms], _store.StoredRooms);
        Assert.Equal
        (
            new WorkAttempt(Other, LeaseExpiresUtc: null, "abc"),
            await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None)
        );
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreRoomsAsync_when_the_run_has_no_such_lookup_or_the_result_is_null_throws_and_keeps_nothing(bool swapsTheIds)
    {
        _store.SetLookupAttempt(swapsTheIds ? Theirs : Mine, swapsTheIds ? Mine : Other, new WorkAttempt(Other, Instant, ResultSha256: null));
        _store.SetFlightSetAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.StoreRoomsAsync(Rooms("abc"), CancellationToken.None));

        Assert.Contains(Theirs.ToString(), exception.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentNullException>("rooms", () => _store.StoreRoomsAsync(null!, CancellationToken.None));
        Assert.Empty(_store.StoredRooms);
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreRoomsAsync_when_the_lookup_says_another_attempt_or_has_a_result_stores_nothing_and_says_so(bool hasResult)
    {
        var held = hasResult
            ? new WorkAttempt(Other, Instant, "abc")
            : new WorkAttempt(Mine, Instant, ResultSha256: null);
        _store.SetLookupAttempt(Mine, Theirs, held);

        Assert.False(await _store.StoreRoomsAsync(Rooms("abc"), CancellationToken.None));
        Assert.Empty(_store.StoredRooms);
        Assert.Same(held, await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreFlightsAsync_when_the_flight_set_says_another_attempt_or_has_a_result_stores_nothing_and_says_so(bool hasResult)
    {
        var held = hasResult
            ? new WorkAttempt(Other, Instant, "abc")
            : new WorkAttempt(Mine, Instant, ResultSha256: null);
        _store.SetFlightSetAttempt(Mine, Theirs, held);

        Assert.False(await _store.StoreFlightsAsync(FlightsResult("abc"), CancellationToken.None));
        Assert.Empty(_store.StoredFlights);
        Assert.Same(held, await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
    }



    [Fact]
    public async Task BeforeNextStore_when_set_runs_once_before_the_next_result_is_looked_at()
    {
        _store.SetLookupAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));
        _store.SetFlightSetAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));
        var runs = 0;
        _store.BeforeNextStore = () =>
        {
            runs++;
            _store.SetLookupAttempt(Mine, Theirs, new WorkAttempt(Mine, Instant, ResultSha256: null));
        };

        Assert.False(await _store.StoreRoomsAsync(Rooms("abc"), CancellationToken.None));
        Assert.True(await _store.StoreFlightsAsync(FlightsResult("abc"), CancellationToken.None));
        Assert.Equal(1, runs);
        Assert.Null(_store.BeforeNextStore);
    }



    [Fact]
    public async Task ReadFlightSetAttemptAsync_when_an_attempt_was_set_gives_it_for_that_run_and_flight_set_only()
    {
        var attempt = new WorkAttempt(Other, Instant, ResultSha256: null);
        _store.SetFlightSetAttempt(Mine, Theirs, attempt);

        Assert.Same(attempt, await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Theirs, Mine, CancellationToken.None));
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Mine, Other, CancellationToken.None));
        Assert.Null(await _store.ReadFlightSetAttemptAsync(Other, Theirs, CancellationToken.None));
        Assert.Null(await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Throws<ArgumentNullException>("attempt", () => _store.SetFlightSetAttempt(Mine, Theirs, null!));
    }



    [Fact]
    public async Task StoreFlightsAsync_when_given_a_result_keeps_it_and_the_attempt_carries_its_hash_and_no_lease()
    {
        _store.SetFlightSetAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));
        var flights = FlightsResult("abc");

        var isStored = await _store.StoreFlightsAsync(flights, CancellationToken.None);

        Assert.True(isStored);
        Assert.Equal([flights], _store.StoredFlights);
        Assert.Equal
        (
            new WorkAttempt(Other, LeaseExpiresUtc: null, "abc"),
            await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None)
        );
        Assert.Empty(_store.StoredRooms);
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoreFlightsAsync_when_the_run_has_no_such_flight_set_or_the_result_is_null_throws_and_keeps_nothing(bool swapsTheIds)
    {
        _store.SetFlightSetAttempt(swapsTheIds ? Theirs : Mine, swapsTheIds ? Mine : Other, new WorkAttempt(Other, Instant, ResultSha256: null));
        _store.SetLookupAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.StoreFlightsAsync(FlightsResult("abc"), CancellationToken.None));

        Assert.Contains(Theirs.ToString(), exception.Message, StringComparison.Ordinal);
        await Assert.ThrowsAsync<ArgumentNullException>("flights", () => _store.StoreFlightsAsync(null!, CancellationToken.None));
        Assert.Empty(_store.StoredFlights);
    }



    [Fact]
    public async Task Calls_when_cancelled_throw_and_change_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var held = new RunState(Mine, RunStatus.Incomplete, Instant, LastClaimUtc: null);
        _store.Hold(held);
        _store.Hold(Mine, Lookup("RES1"));
        _store.Hold(Mine, Flights("AAA"));
        _store.SetLookupAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));
        _store.SetFlightSetAttempt(Mine, Theirs, new WorkAttempt(Other, Instant, ResultSha256: null));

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
        Assert.Equal(new WorkAttempt(Other, Instant, ResultSha256: null), await _store.ReadFlightSetAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Empty(_store.StoredRooms);
        Assert.Equal(new WorkAttempt(Other, Instant, ResultSha256: null), await _store.ReadLookupAttemptAsync(Mine, Theirs, CancellationToken.None));
        Assert.Empty(_store.Reopened);
        Assert.Empty(_store.Closures);
        Assert.Empty(_store.Claims);
        Assert.Empty(_store.Created);
        Assert.Same(held, _store.LastRun);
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
            Attempt = Other,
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
            Attempt = Other,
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
