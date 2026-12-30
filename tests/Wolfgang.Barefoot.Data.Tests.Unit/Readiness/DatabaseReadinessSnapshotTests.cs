using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Readiness;

/// <summary>
/// <see cref="DatabaseReadiness.Snapshot"/>: one reading whose state and values agree, before, during
/// and after a probe (#886).
/// </summary>
public sealed class DatabaseReadinessSnapshotTests
{
    private static readonly SchemaStatus Current = SchemaProbe.Compare(["001_a"], ["001_a"]);

    private static readonly SchemaStatus Behind = SchemaProbe.Compare(["001_a", "002_b"], ["001_a"]);

    private readonly FakeTimeProvider _clock = TestClock.Create();



    [Fact]
    public async Task Snapshot_when_nothing_has_asked_is_Unknown_with_no_values_and_starts_no_probe()
    {
        var readiness = Readiness(_ => Task.FromResult(Current));

        var before = readiness.Snapshot();
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        Assert.Equal(new ReadinessSnapshot(ReadinessState.Unknown, 0, TimeSpan.Zero, null, null), before);
        Assert.Equal(1, readiness.Attempts);
    }



    [Fact]
    public async Task Snapshot_when_the_allowance_is_used_up_pairs_the_state_with_its_reset()
    {
        var readiness = Readiness(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("monthly free allowance")));
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        var snapshot = readiness.Snapshot();

        Assert.Equal(ReadinessState.QuotaExhausted, snapshot.State);
        Assert.Equal(new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), snapshot.ResetsAtUtc);
    }



    [Fact]
    public async Task Snapshot_when_a_probe_after_the_reset_is_in_flight_keeps_the_reset_until_the_probe_ends()
    {
        var answer = new TaskCompletionSource<SchemaStatus>();
        var first = true;
        var readiness = Readiness
        (
            _ =>
            {
                if (first)
                {
                    first = false;

                    return Task.FromException<SchemaStatus>(new InvalidOperationException("monthly free allowance"));
                }

#pragma warning disable VSTHRD003 // The test owns this answer and completes it below; handing it out as the probe's result is how the probe is held in flight.
                return answer.Task;
#pragma warning restore VSTHRD003
            }
        );
        await readiness.WaitUntilReadyAsync(CancellationToken.None);
        _clock.SetUtcNow(readiness.Snapshot().ResetsAtUtc!.Value);
        readiness.Check();

        var during = readiness.Snapshot();
        answer.SetResult(Current);
        await readiness.WaitUntilReadyAsync(CancellationToken.None);
        var after = readiness.Snapshot();

        Assert.Equal(ReadinessState.Waking, during.State);
        Assert.NotNull(during.ResetsAtUtc);
        Assert.Equal(new ReadinessSnapshot(ReadinessState.Ready, 2, TimeSpan.Zero, null, Current), after);
    }



    [Fact]
    public async Task Snapshot_when_a_migration_is_missing_pairs_the_state_with_the_schema()
    {
        var readiness = Readiness(_ => Task.FromResult(Behind));
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        var snapshot = readiness.Snapshot();

        Assert.Equal(ReadinessState.MissingMigration, snapshot.State);
        Assert.Same(Behind, snapshot.Schema);
    }



    [Fact]
    public async Task Snapshot_when_a_failure_follows_an_answer_keeps_the_schema_of_the_answer()
    {
        var first = true;
        var readiness = Readiness
        (
            _ =>
            {
                if (first)
                {
                    first = false;

                    return Task.FromResult(Behind);
                }

                return Task.FromException<SchemaStatus>(new InvalidOperationException("no route to host"));
            }
        );
        await readiness.WaitUntilReadyAsync(CancellationToken.None);
        _clock.Advance(DatabaseReadiness.ReprobeInterval);
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        var snapshot = readiness.Snapshot();

        Assert.Equal(ReadinessState.Unavailable, snapshot.State);
        Assert.Same(Behind, snapshot.Schema);
        Assert.Null(snapshot.ResetsAtUtc);
    }



    private DatabaseReadiness Readiness(Func<CancellationToken, Task<SchemaStatus>> probe)
    {
        return new DatabaseReadiness
        (
            probe,
            new FreeQuotaClassifier(FreeQuotaClassifier.DefaultErrorNumbers, FreeQuotaClassifier.DefaultMessagePattern, _ => []),
            _clock
        );
    }
}
