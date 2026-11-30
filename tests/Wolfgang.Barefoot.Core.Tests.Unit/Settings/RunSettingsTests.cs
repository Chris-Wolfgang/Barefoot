using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

/// <summary>
/// The run settings have the names, defaults and floors of ADR 0011 §10 and §11.
/// </summary>
public sealed class RunSettingsTests
{
    [Fact]
    public void MinLeadDays_when_read_is_four_days_and_refuses_a_negative_number()
    {
        Assert.Equal("run.min_lead_days", RunSettings.MinLeadDays.Name);
        Assert.Equal(4, RunSettings.MinLeadDays.Default);
        Assert.False(RunSettings.MinLeadDays.RequiresRestart);
        Assert.Null(RunSettings.MinLeadDays.Validate(0));
        Assert.Equal("The lead time cannot be below 0 days.", RunSettings.MinLeadDays.Validate(-1));
    }



    [Fact]
    public void PolitenessDelayMs_when_read_is_2500_and_refuses_less_than_a_second()
    {
        Assert.Equal("run.politeness_delay_ms", RunSettings.PolitenessDelayMs.Name);
        Assert.Equal(2500, RunSettings.PolitenessDelayMs.Default);
        Assert.False(RunSettings.PolitenessDelayMs.RequiresRestart);
        Assert.Null(RunSettings.PolitenessDelayMs.Validate(1000));
        Assert.Equal
        (
            "The pause between two lookups is at least 1000 milliseconds.",
            RunSettings.PolitenessDelayMs.Validate(999)
        );
    }



    [Fact]
    public void PolitenessJitterMs_when_read_is_750_and_refuses_a_negative_number()
    {
        Assert.Equal("run.politeness_jitter_ms", RunSettings.PolitenessJitterMs.Name);
        Assert.Equal(750, RunSettings.PolitenessJitterMs.Default);
        Assert.False(RunSettings.PolitenessJitterMs.RequiresRestart);
        Assert.Null(RunSettings.PolitenessJitterMs.Validate(0));
        Assert.Equal
        (
            "The random part of the pause cannot be below 0 milliseconds.",
            RunSettings.PolitenessJitterMs.Validate(-1)
        );
    }



    [Fact]
    public void Descriptions_when_read_say_what_each_setting_is()
    {
        Assert.Equal("How many days ahead of the day of a run the earliest check-in is.", RunSettings.MinLeadDays.Description);
        Assert.Equal
        (
            "The pause between two lookups against the booking site, in milliseconds.",
            RunSettings.PolitenessDelayMs.Description
        );
        Assert.Equal
        (
            "The most that is added at random to the pause between two lookups, in milliseconds.",
            RunSettings.PolitenessJitterMs.Description
        );
    }
}
