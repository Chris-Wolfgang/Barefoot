using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ReadinessReportTests
{
    [Fact]
    public async Task ResponseOf_when_Ready_has_no_code_and_no_pending_migration()
    {
        var clock = TestClock.Create();
        var readiness = await Readinesses.AfterAsync
        (
            async _ =>
            {
                await Task.Yield();
                clock.Advance(TimeSpan.FromMilliseconds(2500));

                return Readinesses.Current;
            },
            clock
        );

        Assert.Equal
        (
            new ReadinessResponse(ReadinessStatus.Ready, null, null, 1, 2.5, null, []),
            ReadinessReport.ResponseOf(readiness)
        );
        Assert.Null(ReadinessReport.ErrorOf(readiness));
    }



    [Fact]
    public async Task ResponseOf_when_a_migration_is_missing_names_each_one()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Behind));

        var response = ReadinessReport.ResponseOf(readiness);

        Assert.Equal(ReadinessStatus.MissingMigration, response.State);
        Assert.Equal(DatabaseErrors.MissingMigration.Name, response.Code);
        Assert.Equal("Missing migration: 002_b, 003_c. Run `bf-maint migrate`.", response.Message);
        Assert.Equal(["002_b", "003_c"], response.PendingMigrations);
    }



    [Fact]
    public async Task ResponseOf_when_the_allowance_is_used_up_names_when_it_resets()
    {
        var failure = new InvalidOperationException("monthly free allowance");
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(failure));

        var response = ReadinessReport.ResponseOf(readiness);

        Assert.Equal(ReadinessStatus.QuotaExhausted, response.State);
        Assert.Equal(DatabaseErrors.QuotaExhausted.Name, response.Code);
        Assert.Equal("The database's free allowance for this month is used up. It resets at 2026-02-01 00:00 UTC.", response.Message);
        Assert.Equal(new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), response.ResetsAtUtc);
        Assert.Empty(response.PendingMigrations);
    }



    [Fact]
    public async Task ErrorOf_when_the_schema_is_newer_is_newer_schema()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Ahead));

        Assert.Equal((DatabaseErrors.NewerSchema, DatabaseErrors.NewerSchema.Format()), ReadinessReport.ErrorOf(readiness));
    }



    [Fact]
    public async Task ErrorOf_when_the_probe_failed_is_unavailable()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("down")));

        Assert.Equal((DatabaseErrors.Unavailable, DatabaseErrors.Unavailable.Format()), ReadinessReport.ErrorOf(readiness));
    }



    [Fact]
    public void ResponseOf_when_nothing_has_asked_is_Unknown_with_the_code_of_waking()
    {
        var readiness = Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create());

        var response = ReadinessReport.ResponseOf(readiness);

        Assert.Equal(ReadinessStatus.Unknown, response.State);
        Assert.Equal(DatabaseErrors.Waking.Name, response.Code);
        Assert.Equal(0, response.Attempts);
    }



    [Fact]
    public void ErrorOf_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => ReadinessReport.ErrorOf(null!));
    }



    [Fact]
    public async Task RefusalOf_when_a_migration_is_missing_carries_the_code_and_the_names()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Behind));

        var refusal = ReadinessReport.RefusalOf(readiness);

        Assert.Equal(DatabaseErrors.MissingMigration, refusal!.Code);
        Assert.Equal("Missing migration: 002_b, 003_c. Run `bf-maint migrate`.", refusal.Message);
    }



    [Fact]
    public async Task RefusalOf_when_Ready_is_null()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        Assert.Null(ReadinessReport.RefusalOf(readiness));
    }



    [Fact]
    public void RefusalOf_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => ReadinessReport.RefusalOf(null!));
    }



    [Fact]
    public void ResponseOf_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => ReadinessReport.ResponseOf(null!));
    }



    [Fact]
    public void ReadinessStatus_when_compared_with_the_state_has_the_same_names_and_numbers()
    {
        Assert.Equal
        (
            Enum.GetValues<Wolfgang.Barefoot.Data.Readiness.ReadinessState>().Select(state => $"{state}={(int)state}"),
            Enum.GetValues<ReadinessStatus>().Select(status => $"{status}={(int)status}")
        );
    }
}
