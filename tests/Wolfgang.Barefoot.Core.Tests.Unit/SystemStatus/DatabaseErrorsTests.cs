using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Core.Tests.Unit.SystemStatus;

public sealed class DatabaseErrorsTests
{
    [Fact]
    public void Waking_when_read_is_a_503_warning_that_asks_to_wait()
    {
        Assert.Equal("database.waking", DatabaseErrors.Waking.Name);
        Assert.Equal(503, DatabaseErrors.Waking.Status);
        Assert.Equal(ErrorSeverity.Warning, DatabaseErrors.Waking.Severity);
        Assert.Equal("Warming up. Please wait…", DatabaseErrors.Waking.Format());
    }



    [Fact]
    public void QuotaExhausted_when_formatted_names_the_instant_the_allowance_resets()
    {
        Assert.Equal("database.quota_exhausted", DatabaseErrors.QuotaExhausted.Name);
        Assert.Equal(503, DatabaseErrors.QuotaExhausted.Status);
        Assert.Equal
        (
            "The database's free allowance for this month is used up. It resets at 2026-12-01 00:00 UTC.",
            DatabaseErrors.QuotaExhausted.Format("2026-12-01 00:00 UTC")
        );
    }



    [Fact]
    public void MissingMigration_when_formatted_names_the_migrations_and_the_verb_that_applies_them()
    {
        Assert.Equal("database.missing_migration", DatabaseErrors.MissingMigration.Name);
        Assert.Equal(503, DatabaseErrors.MissingMigration.Status);
        Assert.Equal
        (
            "Missing migration: 20261125193944_InitialCreate. Run `bf-maint migrate`.",
            DatabaseErrors.MissingMigration.Format("20261125193944_InitialCreate")
        );
    }



    [Fact]
    public void NewerSchema_when_read_says_to_deploy_the_matching_version()
    {
        Assert.Equal("database.newer_schema", DatabaseErrors.NewerSchema.Name);
        Assert.Equal(503, DatabaseErrors.NewerSchema.Status);
        Assert.Equal("The database is newer than this build. Deploy the matching API version.", DatabaseErrors.NewerSchema.Format());
    }



    [Fact]
    public void Unavailable_when_read_is_a_503()
    {
        Assert.Equal("database.unavailable", DatabaseErrors.Unavailable.Name);
        Assert.Equal(503, DatabaseErrors.Unavailable.Status);
        Assert.Equal("The database cannot be reached.", DatabaseErrors.Unavailable.Format());
    }
}
