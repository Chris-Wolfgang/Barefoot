using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRunStoreSurvivorTests
{
    private static readonly Guid RunId = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid FlightSetId = Guid.Parse("22222222-2222-4222-8222-222222222222");

    private static readonly Guid Attempt = Guid.Parse("33333333-3333-4333-8333-333333333333");

    private static readonly Guid Stale = Guid.Parse("44444444-4444-4444-8444-444444444444");

    private static readonly DateTimeOffset Instant = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();



    [Fact]
    public async Task StoreFlightsAsync_when_overtaken_runs_the_hook_before_the_flight_set_is_looked_at()
    {
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Stale, Instant, ResultSha256: null));
        var runs = 0;
        _store.BeforeNextStore = () =>
        {
            runs++;
            _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Instant, ResultSha256: null));
        };

        var isStored = await _store.StoreFlightsAsync
        (
            new FlightsToStore
            {
                RunId = RunId,
                FlightSetId = FlightSetId,
                Attempt = Attempt,
                Status = WorkStatus.Succeeded,
                ResultSha256 = "abc",
                CapturedUtc = Instant,
            },
            CancellationToken.None
        );

        Assert.True(isStored);
        Assert.Equal(1, runs);
        Assert.Null(_store.BeforeNextStore);
    }
}
