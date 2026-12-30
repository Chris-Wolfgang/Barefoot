using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

/// <summary>
/// The report and the 503 built from one <see cref="ReadinessSnapshot"/>, including a reading whose state
/// lacks the value it is reported with, which once threw on <c>ResetsAtUtc!.Value</c> (#886).
/// </summary>
public sealed class ReadinessSnapshotReportTests
{
    private static readonly DateTimeOffset ResetsAt = new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);



    [Fact]
    public void RefusalIn_when_the_allowance_is_used_up_names_the_reset_of_the_same_reading()
    {
        var refusal = ReadinessReport.RefusalIn(Snapshot(ReadinessState.QuotaExhausted, ResetsAt));

        Assert.Equal(DatabaseErrors.QuotaExhausted, refusal!.Code);
        Assert.Contains("2026-02-01 00:00 UTC", refusal.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void RefusalIn_when_the_allowance_is_used_up_without_a_reset_is_Unavailable_and_does_not_throw()
    {
        var refusal = ReadinessReport.RefusalIn(Snapshot(ReadinessState.QuotaExhausted, resetsAtUtc: null));

        Assert.Equal(DatabaseErrors.Unavailable, refusal!.Code);
    }



    [Fact]
    public void RefusalIn_when_a_migration_is_missing_without_a_schema_is_Unavailable_and_does_not_throw()
    {
        var refusal = ReadinessReport.RefusalIn(Snapshot(ReadinessState.MissingMigration, resetsAtUtc: null));

        Assert.Equal(DatabaseErrors.Unavailable, refusal!.Code);
    }



    [Fact]
    public void RefusalIn_when_Unavailable_is_Unavailable()
    {
        var refusal = ReadinessReport.RefusalIn(Snapshot(ReadinessState.Unavailable, resetsAtUtc: null));

        Assert.Equal(DatabaseErrors.Unavailable, refusal!.Code);
    }



    [Fact]
    public void RefusalIn_when_Waking_is_Waking()
    {
        var refusal = ReadinessReport.RefusalIn(Snapshot(ReadinessState.Waking, resetsAtUtc: null));

        Assert.Equal(DatabaseErrors.Waking, refusal!.Code);
    }



    [Fact]
    public void ResponseIn_when_the_allowance_is_used_up_without_a_reset_reports_Unavailable_throughout()
    {
        var response = ReadinessReport.ResponseIn(Snapshot(ReadinessState.QuotaExhausted, resetsAtUtc: null));

        Assert.Equal
        (
            new ReadinessResponse(ReadinessStatus.Unavailable, DatabaseErrors.Unavailable.Name, DatabaseErrors.Unavailable.Format(), 3, 1.5, null, []),
            response
        );
    }



    [Fact]
    public void ResponseIn_when_a_migration_is_missing_without_a_schema_reports_Unavailable_and_no_pending_migration()
    {
        var response = ReadinessReport.ResponseIn(Snapshot(ReadinessState.MissingMigration, resetsAtUtc: null));

        Assert.Equal(ReadinessStatus.Unavailable, response.State);
        Assert.Equal(DatabaseErrors.Unavailable.Name, response.Code);
        Assert.Empty(response.PendingMigrations);
    }



    [Fact]
    public void ResponseIn_when_the_allowance_is_used_up_carries_the_state_and_reset_of_the_same_reading()
    {
        var response = ReadinessReport.ResponseIn(Snapshot(ReadinessState.QuotaExhausted, ResetsAt));

        Assert.Equal(ReadinessStatus.QuotaExhausted, response.State);
        Assert.Equal(DatabaseErrors.QuotaExhausted.Name, response.Code);
        Assert.Equal(ResetsAt, response.ResetsAtUtc);
    }



    [Fact]
    public void ErrorIn_when_Ready_is_null()
    {
        Assert.Null(ReadinessReport.ErrorIn(Snapshot(ReadinessState.Ready, resetsAtUtc: null)));
    }



    [Fact]
    public void ProblemIn_when_the_allowance_is_used_up_without_a_reset_is_Unavailable()
    {
        var problem = ReadinessProblem.In(Snapshot(ReadinessState.QuotaExhausted, resetsAtUtc: null));

        Assert.Equal(DatabaseErrors.Unavailable, problem!.Code);
    }



    [Fact]
    public void ProblemIn_when_Ready_is_null()
    {
        Assert.Null(ReadinessProblem.In(Snapshot(ReadinessState.Ready, resetsAtUtc: null)));
    }



    [Fact]
    public void RefusalIn_when_given_no_snapshot_throws()
    {
        Assert.Throws<ArgumentNullException>("snapshot", () => ReadinessReport.RefusalIn(null!));
    }



    [Fact]
    public void ResponseIn_when_given_no_snapshot_throws()
    {
        Assert.Throws<ArgumentNullException>("snapshot", () => ReadinessReport.ResponseIn(null!));
    }



    [Fact]
    public void ProblemIn_when_given_no_snapshot_throws()
    {
        Assert.Throws<ArgumentNullException>("snapshot", () => ReadinessProblem.In(null!));
    }



    private static ReadinessSnapshot Snapshot(ReadinessState state, DateTimeOffset? resetsAtUtc)
    {
        return new ReadinessSnapshot(state, 3, TimeSpan.FromSeconds(1.5), resetsAtUtc, Schema: null);
    }
}
