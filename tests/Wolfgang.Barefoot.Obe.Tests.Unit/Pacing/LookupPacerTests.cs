using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Pacing;

/// <summary>
/// Lookups wait the run's delay plus jitter after the one before ended (DESIGN §3; Barefoot#86).
/// </summary>
public sealed class LookupPacerTests
{
    private static readonly WorkerSettings Settings = new(PolitenessDelayMs: 2_500, PolitenessJitterMs: 1_000);



    [Fact]
    public void WaitTurnAsync_when_no_lookup_has_ended_lets_the_first_start_at_once()
    {
        var pacer = new LookupPacer(Settings, TestClock.Create(), most => most);

        Assert.True(pacer.WaitTurnAsync(CancellationToken.None).IsCompletedSuccessfully);
    }



    [Fact]
    public async Task WaitTurnAsync_when_a_lookup_has_ended_waits_the_delay_plus_the_jitter()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(Settings, clock, _ => 400);
        pacer.LookupEnded();

        var turn = pacer.WaitTurnAsync(CancellationToken.None);

        clock.Advance(TimeSpan.FromMilliseconds(2_899));
        Assert.False(turn.IsCompleted);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        await turn;
    }



    [Fact]
    public void WaitTurnAsync_when_the_pause_has_already_passed_lets_the_lookup_start_at_once()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(Settings, clock, most => most);
        pacer.LookupEnded();

        clock.Advance(TimeSpan.FromMilliseconds(3_500));

        Assert.True(pacer.WaitTurnAsync(CancellationToken.None).IsCompletedSuccessfully);
    }



    [Fact]
    public async Task WaitTurnAsync_when_the_lookup_took_time_counts_the_pause_from_its_end()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(Settings, clock, _ => 0);
        pacer.LookupEnded();
        clock.Advance(TimeSpan.FromSeconds(10));
        await pacer.WaitTurnAsync(CancellationToken.None);

        clock.Advance(TimeSpan.FromSeconds(30));
        pacer.LookupEnded();
        var turn = pacer.WaitTurnAsync(CancellationToken.None);

        clock.Advance(TimeSpan.FromMilliseconds(2_499));
        Assert.False(turn.IsCompleted);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        await turn;
    }



    [Fact]
    public void WaitTurnAsync_when_asked_gives_the_jitter_source_the_run_s_most_jitter()
    {
        var asked = new List<int>();
        var pacer = new LookupPacer(Settings, TestClock.Create(), most =>
        {
            asked.Add(most);
            return 0;
        });
        pacer.LookupEnded();

        _ = pacer.WaitTurnAsync(CancellationToken.None);

        Assert.Equal([1_000], asked);
    }



    [Fact]
    public async Task WaitTurnAsync_when_cancelled_while_waiting_stops_the_wait()
    {
        using var stop = new CancellationTokenSource();
        var pacer = new LookupPacer(Settings, TestClock.Create(), most => most);
        pacer.LookupEnded();

        var turn = pacer.WaitTurnAsync(stop.Token);
        await stop.CancelAsync();

        OperationCanceledException? caught = null;
        try
        {
            await turn;
        }
        catch (OperationCanceledException exception)
        {
            caught = exception;
        }

        Assert.NotNull(caught);
    }



    [Fact]
    public async Task WaitTurnAsync_when_already_cancelled_throws_before_waiting()
    {
        var pacer = new LookupPacer(Settings, TestClock.Create(), most => most);

        await Assert.ThrowsAsync<OperationCanceledException>(() => pacer.WaitTurnAsync(new CancellationToken(canceled: true)));
    }



    [Fact]
    public void Constructor_when_given_only_the_run_s_values_draws_the_jitter_itself()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(new WorkerSettings(0, 0), clock);
        pacer.LookupEnded();

        Assert.True(pacer.WaitTurnAsync(CancellationToken.None).IsCompletedSuccessfully);
    }



    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void Constructor_when_a_value_is_negative_throws(int delayMs, int jitterMs)
    {
        Assert.Throws<ArgumentOutOfRangeException>
        (
            "settings",
            () => new LookupPacer(new WorkerSettings(delayMs, jitterMs), TestClock.Create())
        );
    }



    [Fact]
    public void Constructor_when_an_argument_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("settings", () => new LookupPacer(null!, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("clock", () => new LookupPacer(Settings, null!));
        Assert.Throws<ArgumentNullException>("jitter", () => new LookupPacer(Settings, TestClock.Create(), null!));
    }
}
