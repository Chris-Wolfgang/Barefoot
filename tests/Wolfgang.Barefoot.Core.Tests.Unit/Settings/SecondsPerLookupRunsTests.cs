using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Settings;

/// <summary>
/// How many runs the search cost preview averages the time of one lookup over (Barefoot#812).
/// </summary>
public sealed class SecondsPerLookupRunsTests
{
    private const string Refusal = "The time of one lookup is averaged over 1 to 100 runs.";



    [Fact]
    public void SecondsPerLookupRuns_when_read_is_five_runs_and_refuses_a_number_outside_one_to_a_hundred()
    {
        Assert.Equal("run.seconds_per_lookup_runs", RunSettings.SecondsPerLookupRuns.Name);
        Assert.Equal(5, RunSettings.SecondsPerLookupRuns.Default);
        Assert.False(RunSettings.SecondsPerLookupRuns.RequiresRestart);
        Assert.Equal
        (
            "How many of the latest runs the time of one lookup is averaged over, for the cost a search adds to a run.",
            RunSettings.SecondsPerLookupRuns.Description
        );
        Assert.Null(RunSettings.SecondsPerLookupRuns.Validate(1));
        Assert.Null(RunSettings.SecondsPerLookupRuns.Validate(100));
        Assert.Equal(Refusal, RunSettings.SecondsPerLookupRuns.Validate(0));
        Assert.Equal(Refusal, RunSettings.SecondsPerLookupRuns.Validate(101));
        Assert.Equal(100, RunSettings.MaxSecondsPerLookupRuns);
    }
}
