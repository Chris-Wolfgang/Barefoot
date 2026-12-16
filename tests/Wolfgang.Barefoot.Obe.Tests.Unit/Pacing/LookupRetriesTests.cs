using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Pacing;

/// <summary>
/// A failed lookup is tried again a set number of times, each try paced (DESIGN §5; Barefoot#86).
/// </summary>
public sealed class LookupRetriesTests : IDisposable
{
    private static readonly WorkerSettings NoPause = new(PolitenessDelayMs: 0, PolitenessJitterMs: 0);

    private readonly CancellationTokenSource _stop = new();



    public void Dispose()
    {
        _stop.Dispose();
    }



    [Fact]
    public async Task RunAsync_when_the_first_try_succeeds_runs_the_lookup_once()
    {
        var lookup = new Lookup(failures: 0);

        var result = await LookupRetries.RunAsync(lookup.RunAsync, 2, Pacer(), CancellationToken.None);

        Assert.Equal(1, result);
        Assert.Equal(1, lookup.Tries);
    }



    [Fact]
    public async Task RunAsync_when_a_try_fails_tries_again_and_returns_what_succeeded()
    {
        var lookup = new Lookup(failures: 2);

        var result = await LookupRetries.RunAsync(lookup.RunAsync, 2, Pacer(), CancellationToken.None);

        Assert.Equal(3, result);
        Assert.Equal(3, lookup.Tries);
    }



    [Fact]
    public async Task RunAsync_when_every_try_fails_lets_the_last_failure_out()
    {
        var lookup = new Lookup(failures: 5);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => LookupRetries.RunAsync(lookup.RunAsync, 2, Pacer(), CancellationToken.None));

        Assert.Equal("Try 3 failed.", thrown.Message);
        Assert.Equal(3, lookup.Tries);
    }



    [Fact]
    public async Task RunAsync_when_there_are_no_retries_tries_once()
    {
        var lookup = new Lookup(failures: 1);

        await Assert.ThrowsAsync<TimeoutException>(() => LookupRetries.RunAsync(lookup.RunAsync, 0, Pacer(), CancellationToken.None));

        Assert.Equal(1, lookup.Tries);
    }



    [Fact]
    public async Task RunAsync_when_the_operator_stops_the_lookup_does_not_try_again()
    {
        var tries = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => LookupRetries.RunAsync
            (
                token =>
                {
                    tries++;
                    _stop.Cancel();
                    return Task.FromCanceled<int>(token);
                },
                2,
                Pacer(),
                _stop.Token
            )
        );

        Assert.Equal(1, tries);
    }



    [Fact]
    public async Task RunAsync_when_a_wait_cancels_itself_counts_it_as_failed_and_tries_again()
    {
        var tries = 0;

        var result = await LookupRetries.RunAsync
        (
            _ => ++tries == 1
                ? Task.FromException<int>(new OperationCanceledException("The page wait gave up."))
                : Task.FromResult(tries),
            1,
            Pacer(),
            CancellationToken.None
        );

        Assert.Equal(2, result);
    }



    [Fact]
    public async Task RunAsync_when_a_try_fails_waits_the_run_s_pause_before_the_next()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(new WorkerSettings(PolitenessDelayMs: 2_000, PolitenessJitterMs: 0), clock, _ => 0);
        var lookup = new Lookup(failures: 1);

        var run = LookupRetries.RunAsync(lookup.RunAsync, 1, pacer, CancellationToken.None);

        Assert.Equal(1, lookup.Tries);

        clock.Advance(TimeSpan.FromMilliseconds(1_999));
        Assert.Equal(1, lookup.Tries);

        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(2, await run);
    }



    [Fact]
    public async Task RunAsync_when_the_lookup_succeeds_tells_the_pacer_it_ended()
    {
        var clock = TestClock.Create();
        var pacer = new LookupPacer(new WorkerSettings(PolitenessDelayMs: 2_000, PolitenessJitterMs: 0), clock, _ => 0);

        await LookupRetries.RunAsync(new Lookup(failures: 0).RunAsync, 0, pacer, CancellationToken.None);

        Assert.False(pacer.WaitTurnAsync(CancellationToken.None).IsCompleted);
    }



    [Fact]
    public async Task RunAsync_when_an_argument_is_missing_or_negative_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("lookup", () => LookupRetries.RunAsync<int>(null!, 0, Pacer(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("retries", () => LookupRetries.RunAsync(new Lookup(0).RunAsync, -1, Pacer(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("pacer", () => LookupRetries.RunAsync(new Lookup(0).RunAsync, 0, null!, CancellationToken.None));
    }



    private static LookupPacer Pacer() => new(NoPause, TestClock.Create(), _ => 0);



    /// <summary>A lookup that fails its first tries with a <see cref="TimeoutException"/>, then returns its try number.</summary>
    private sealed class Lookup(int failures)
    {
        public int Tries { get; private set; }



        public Task<int> RunAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Tries++;

            return Tries <= failures
                ? Task.FromException<int>(new TimeoutException($"Try {Tries} failed."))
                : Task.FromResult(Tries);
        }
    }
}
