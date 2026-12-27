using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A worker claims one room lookup at a time; the API sets the lease, and a run that is finished or
/// unknown hands out nothing (ADR 0003; ADR 0011 §9).
/// </summary>
public sealed class RunClaimsTests
{
    private static readonly Guid RunId = Guid.Parse("152c3d4e-5667-4708-8c9a-3b4c5d6e7f80");

    private static readonly Guid OtherRunId = Guid.Parse("263d4e5f-6778-4819-9dab-4c5d6e7f8091");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly ClaimRequest Worker = new("worker-1");

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly RunClaims _claims;



    public RunClaimsTests()
    {
        _claims = new RunClaims(_store, _settings, TestClock.At(Now));
        _store.Hold(new RunState(RunId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.Create();

        Assert.Throws<ArgumentNullException>("store", () => new RunClaims(null!, _settings, clock));
        Assert.Throws<ArgumentNullException>("settings", () => new RunClaims(_store, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new RunClaims(_store, _settings, null!));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_waits_leases_it_for_the_default_five_minutes()
    {
        _store.Hold(RunId, Lookup());

        var claimed = await _claims.ClaimLookupAsync(RunId, new ClaimRequest(" worker-1 "), CancellationToken.None);

        Assert.NotNull(claimed);
        Assert.Equal("RES1", claimed.ResortCode);
        Assert.Equal(Now.AddSeconds(300), claimed.LeaseExpiresUtc);
        Assert.Equal(new WorkClaim(RunId, "worker-1", Now, Now.AddSeconds(300)), Assert.Single(_store.Claims));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_lease_length_is_set_uses_it()
    {
        _settings.Set(RunSettings.LeaseSeconds, 90);
        _store.Hold(RunId, Lookup());

        var claimed = await _claims.ClaimLookupAsync(RunId, Worker, CancellationToken.None);

        Assert.Equal(Now.AddSeconds(90), claimed!.LeaseExpiresUtc);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_worker_name_has_spaces_around_it_or_is_longer_than_is_stored_trims_and_cuts_it()
    {
        _store.Hold(RunId, Lookup());

        await _claims.ClaimLookupAsync(RunId, new ClaimRequest("  " + new string('w', RunText.MaxNameLength + 1)), CancellationToken.None);

        Assert.Equal(new string('w', 200), Assert.Single(_store.Claims).Worker);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_no_lookup_is_left_returns_null()
    {
        Assert.Null(await _claims.ClaimLookupAsync(RunId, Worker, CancellationToken.None));
        Assert.Single(_store.Claims);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_there_is_no_such_run_is_refused_with_not_found_and_claims_nothing()
    {
        _store.Hold(RunId, Lookup());

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _claims.ClaimLookupAsync(OtherRunId, Worker, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotFound, exception.Code);
        Assert.Contains(OtherRunId.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Claims);
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task ClaimLookupAsync_when_the_run_is_finished_is_refused_and_claims_nothing(RunStatus status)
    {
        _store.Hold(new RunState(RunId, status, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.Hold(RunId, Lookup());

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _claims.ClaimLookupAsync(RunId, Worker, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotInProgress, exception.Code);
        Assert.Contains(RunId.ToString(), exception.Message, StringComparison.Ordinal);
        Assert.Empty(_store.Claims);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_a_flight_set_waits_leases_it_for_the_set_length()
    {
        _settings.Set(RunSettings.LeaseSeconds, 120);
        _store.Hold(RunId, Flights());

        var claimed = await _claims.ClaimFlightSetAsync(RunId, new ClaimRequest(" worker-1 "), CancellationToken.None);

        Assert.NotNull(claimed);
        Assert.Equal("HHH", claimed.DepartureAirportCode);
        Assert.Equal(Now.AddSeconds(120), claimed.LeaseExpiresUtc);
        Assert.Equal(new WorkClaim(RunId, "worker-1", Now, Now.AddSeconds(120)), Assert.Single(_store.Claims));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_no_flight_set_is_left_returns_null()
    {
        _store.Hold(RunId, Lookup());

        Assert.Null(await _claims.ClaimFlightSetAsync(RunId, Worker, CancellationToken.None));
        Assert.Single(_store.Claims);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_run_is_unknown_or_finished_or_the_worker_unnamed_claims_nothing()
    {
        _store.Hold(RunId, Flights());

        var unknown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _claims.ClaimFlightSetAsync(OtherRunId, Worker, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentException>
        (
            "request",
            () => _claims.ClaimFlightSetAsync(RunId, new ClaimRequest(" "), CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "request",
            () => _claims.ClaimFlightSetAsync(RunId, null!, CancellationToken.None)
        );
        _store.Hold(new RunState(RunId, RunStatus.Complete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        var finished = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _claims.ClaimFlightSetAsync(RunId, Worker, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotFound, unknown.Code);
        Assert.Same(RunErrors.NotInProgress, finished.Code);
        Assert.Empty(_store.Claims);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_request_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "request",
            () => _claims.ClaimLookupAsync(RunId, null!, CancellationToken.None)
        );
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ClaimLookupAsync_when_the_worker_has_no_name_throws_and_claims_nothing(string worker)
    {
        await Assert.ThrowsAsync<ArgumentException>
        (
            "request",
            () => _claims.ClaimLookupAsync(RunId, new ClaimRequest(worker), CancellationToken.None)
        );

        Assert.Empty(_store.Claims);
    }



    private static ClaimedFlightSet Flights()
    {
        return new ClaimedFlightSet
        (
            Guid.NewGuid(),
            Guid.Empty,
            Now,
            "RES1",
            "HHH",
            "GGG",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            Cabin.Business,
            2,
            0,
            0
        );
    }



    private static ClaimedLookup Lookup()
    {
        return new ClaimedLookup
        (
            Guid.NewGuid(),
            Guid.Empty,
            Now,
            "RES1",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            2,
            0,
            0
        );
    }
}
