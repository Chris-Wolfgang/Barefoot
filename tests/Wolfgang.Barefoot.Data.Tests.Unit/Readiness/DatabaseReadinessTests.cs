using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Readiness;

/// <summary>The readiness state machine of ADR 0001 §2, driven by a probe delegate and a fake clock.</summary>
public sealed class DatabaseReadinessTests
{
    private static readonly SchemaStatus Current = SchemaProbe.Compare(["001_a", "002_b"], ["001_a", "002_b"]);

    private static readonly SchemaStatus Behind = SchemaProbe.Compare(["001_a", "002_b"], ["001_a"]);

    private static readonly SchemaStatus Ahead = SchemaProbe.Compare(["001_a"], ["001_a", "003_z"]);

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private int _probes;



    [Fact]
    public void Check_when_nothing_has_asked_starts_a_probe_and_finds_Waking()
    {
        using var gate = new SemaphoreSlim(0);
        var readiness = Readiness(Held(gate));

        Assert.Equal(ReadinessState.Waking, readiness.Check());
        Assert.Equal(1, readiness.Attempts);
    }



    [Fact]
    public void Check_when_a_probe_is_in_flight_starts_no_other()
    {
        using var gate = new SemaphoreSlim(0);
        var readiness = Readiness(Held(gate));

        readiness.Check();
        readiness.Check();

        Assert.Equal(1, _probes);
    }



    [Fact]
    public void Check_when_the_schema_is_current_is_Ready_and_times_the_probe()
    {
        var readiness = Readiness
        (
            _ =>
            {
                _clock.Advance(TimeSpan.FromSeconds(5));

                return Task.FromResult(Current);
            }
        );

        Assert.Equal(ReadinessState.Ready, readiness.Check());
        Assert.Same(Current, readiness.Schema);
        Assert.Null(readiness.LastError);
        Assert.Equal(TimeSpan.FromSeconds(5), readiness.Elapsed);
    }



    [Fact]
    public void Check_when_the_schema_is_behind_is_MissingMigration()
    {
        var readiness = Readiness(_ => Task.FromResult(Behind));

        Assert.Equal(ReadinessState.MissingMigration, readiness.Check());
        Assert.Equal(["002_b"], readiness.Schema!.Pending);
    }



    [Fact]
    public void Check_when_the_schema_is_ahead_is_NewerSchema()
    {
        var readiness = Readiness(_ => Task.FromResult(Ahead));

        Assert.Equal(ReadinessState.NewerSchema, readiness.Check());
    }



    [Fact]
    public void Check_when_the_free_allowance_is_used_up_is_QuotaExhausted_until_the_next_month()
    {
        var failure = new InvalidOperationException("The monthly free allowance is used up.");
        var readiness = Readiness(_ => Task.FromException<SchemaStatus>(failure));

        Assert.Equal(ReadinessState.QuotaExhausted, readiness.Check());
        Assert.Same(failure, readiness.LastError);
        Assert.Equal(new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), readiness.ResetsAtUtc);
    }



    [Fact]
    public void Check_when_the_probe_fails_otherwise_is_Unavailable_with_the_error()
    {
        var failure = new InvalidOperationException("The server was not found.");
        var readiness = Readiness(_ => Task.FromException<SchemaStatus>(failure));

        Assert.Equal(ReadinessState.Unavailable, readiness.Check());
        Assert.Same(failure, readiness.LastError);
        Assert.Null(readiness.ResetsAtUtc);
    }



    [Fact]
    public async Task Check_when_a_probe_answers_later_becomes_its_state_then()
    {
        var answer = new TaskCompletionSource<SchemaStatus>();
#pragma warning disable VSTHRD003 // The test owns this answer and completes it below; handing it out as the probe's result is how the probe is held in flight.
        var readiness = Readiness(_ => answer.Task);
#pragma warning restore VSTHRD003
        var ended = new TaskCompletionSource<ReadinessState>(TaskCreationOptions.RunContinuationsAsynchronously);

        var waking = readiness.Check();
        readiness.Changed += (_, changed) => ended.TrySetResult(changed.State);
        answer.SetResult(Current);

        Assert.Equal(ReadinessState.Waking, waking);
        Assert.Equal(ReadinessState.Ready, await ended.Task);
    }



    [Fact]
    public void Check_when_it_starts_a_probe_gives_it_a_token_no_request_can_cancel()
    {
        using var gate = new SemaphoreSlim(0);
        var probeTokens = new List<CancellationToken>();
        var readiness = Readiness(Held(gate, probeTokens));

        readiness.Check();
        gate.Release();

        Assert.False(Assert.Single(probeTokens).CanBeCanceled);
    }



    [Theory]
    [InlineData("unavailable")]
    [InlineData("behind")]
    [InlineData("ahead")]
    public void Check_when_a_state_is_probed_again_on_request_waits_the_interval_first(string outcome)
    {
        var readiness = Readiness
        (
            _ => outcome switch
            {
                "behind" => Task.FromResult(Behind),
                "ahead" => Task.FromResult(Ahead),
                _ => Task.FromException<SchemaStatus>(new InvalidOperationException("down")),
            }
        );
        readiness.Check();

        _clock.Advance(DatabaseReadiness.ReprobeInterval - TimeSpan.FromTicks(1));
        readiness.Check();
        var before = _probes;
        _clock.Advance(TimeSpan.FromTicks(1));
        readiness.Check();

        Assert.Equal(1, before);
        Assert.Equal(2, _probes);
    }



    [Fact]
    public void Check_when_the_allowance_is_used_up_probes_again_only_once_it_resets()
    {
        var failure = new InvalidOperationException("free limit reached");
        var readiness = Readiness(_ => _probes == 1 ? Task.FromException<SchemaStatus>(failure) : Task.FromResult(Current));
        readiness.Check();

        var resetsAt = readiness.ResetsAtUtc!.Value;
        _clock.SetUtcNow(resetsAt - TimeSpan.FromTicks(1));
        var before = readiness.Check();
        _clock.SetUtcNow(resetsAt);
        var after = readiness.Check();

        Assert.Equal(ReadinessState.QuotaExhausted, before);
        Assert.Equal(ReadinessState.Ready, after);
        Assert.Null(readiness.LastError);
        Assert.Null(readiness.ResetsAtUtc);
    }



    [Fact]
    public void Check_when_Ready_probes_no_more()
    {
        var readiness = Readiness(_ => Task.FromResult(Current));
        readiness.Check();

        _clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(ReadinessState.Ready, readiness.Check());
        Assert.Equal(1, _probes);
    }



    [Fact]
    public void ConnectionLost_when_Ready_probes_again_on_the_next_request()
    {
        var readiness = Readiness(_ => Task.FromResult(Current));
        readiness.Check();

        readiness.ConnectionLost();
        var lost = readiness.State;
        readiness.Check();

        Assert.Equal(ReadinessState.Unknown, lost);
        Assert.Equal(2, _probes);
    }



    [Fact]
    public void ConnectionLost_when_not_Ready_changes_nothing()
    {
        var readiness = Readiness(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("down")));
        readiness.Check();

        readiness.ConnectionLost();

        Assert.Equal(ReadinessState.Unavailable, readiness.State);
    }



    [Fact]
    public void Changed_when_a_probe_answers_is_raised_for_Waking_and_then_Ready()
    {
        var readiness = Readiness(_ => Task.FromResult(Current));
        var seen = new List<(object? Sender, ReadinessState State)>();
        readiness.Changed += (sender, changed) => seen.Add((sender, changed.State));

        readiness.Check();

        Assert.Equal([(readiness, ReadinessState.Waking), (readiness, ReadinessState.Ready)], seen);
    }



    [Fact]
    public void Constructor_when_given_no_probe_throws()
    {
        Assert.Throws<ArgumentNullException>("probe", () => new DatabaseReadiness(null!, Quota(), _clock));
    }



    [Fact]
    public void Constructor_when_given_no_classifier_throws()
    {
        Assert.Throws<ArgumentNullException>("quota", () => new DatabaseReadiness(_ => Task.FromResult(Current), null!, _clock));
    }



    [Fact]
    public void Constructor_when_given_no_clock_throws()
    {
        Assert.Throws<ArgumentNullException>("clock", () => new DatabaseReadiness(_ => Task.FromResult(Current), Quota(), null!));
    }



    /// <summary>
    /// A probe that answers <see cref="Current"/> once <paramref name="gate"/> is released, noting the
    /// token it was given in <paramref name="tokens"/>.
    /// </summary>
    private static Func<CancellationToken, Task<SchemaStatus>> Held(SemaphoreSlim gate, List<CancellationToken>? tokens = null)
    {
        return async token =>
        {
            tokens?.Add(token);
            await gate.WaitAsync(token);

            return Current;
        };
    }



    private static FreeQuotaClassifier Quota()
    {
        return new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, _ => []);
    }



    private DatabaseReadiness Readiness(Func<CancellationToken, Task<SchemaStatus>> probe)
    {
        return new DatabaseReadiness
        (
            token =>
            {
                _probes++;

                return probe(token);
            },
            Quota(),
            _clock
        );
    }
}
