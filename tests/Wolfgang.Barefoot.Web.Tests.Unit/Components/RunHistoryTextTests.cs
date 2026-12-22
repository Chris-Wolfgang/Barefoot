using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="RunHistoryText"/>: what a row of the Runs page's history says.
/// </summary>
public sealed class RunHistoryTextTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static readonly DateTimeOffset StartedUtc = new(2026, 11, 4, 11, 0, 0, TimeSpan.Zero);



    [Fact]
    public void Started_when_read_is_the_local_day_date_and_time()
    {
        Assert.Equal("Wed 4 Nov 2026, 06:00", RunHistoryText.Started(Run(), NewYork));
    }



    [Fact]
    public void Origin_when_never_resumed_is_the_trigger()
    {
        Assert.Equal("scheduled", RunHistoryText.Origin(Run(), NewYork));
    }



    [Fact]
    public void Origin_when_resumed_the_same_day_adds_the_time_alone()
    {
        var run = Run() with { ResumedUtc = StartedUtc.AddHours(3).AddMinutes(14) };

        Assert.Equal("scheduled \u00b7 resumed 09:14", RunHistoryText.Origin(run, NewYork));
    }



    [Fact]
    public void Origin_when_resumed_on_another_day_adds_the_date_too()
    {
        var run = Run() with { ResumedUtc = StartedUtc.AddDays(1) };

        Assert.Equal("scheduled \u00b7 resumed Thu 5 Nov 2026, 06:00", RunHistoryText.Origin(run, NewYork));
    }



    [Theory]
    [InlineData(RunStatus.InProgress, "In progress", "searches-neutral")]
    [InlineData(RunStatus.Complete, "Complete", "searches-ok")]
    [InlineData(RunStatus.Incomplete, "Incomplete", "searches-warning")]
    [InlineData(RunStatus.Failed, "Failed", "searches-bad")]
    public void Outcome_when_read_names_the_status_and_its_colour(RunStatus status, string words, string colour)
    {
        Assert.Equal(words, RunHistoryText.Outcome(status));
        Assert.Equal(colour, RunHistoryText.OutcomeClass(status));
    }



    [Theory]
    [InlineData(41, "41 min")]
    [InlineData(null, "\u2014")]
    public void Duration_when_read_is_minutes_or_a_dash(int? minutes, string expected)
    {
        Assert.Equal(expected, RunHistoryText.Duration(minutes));
    }



    [Theory]
    [InlineData(212, 212, 0, "212")]
    [InlineData(1208, 1208, 2, "1,208 \u00b7 2 failed")]
    [InlineData(36, 38, 0, "36 of 38")]
    [InlineData(0, 204, 1, "0 of 204 \u00b7 1 failed")]
    public void Work_when_read_says_what_was_done_and_what_failed(int done, int total, int failed, string expected)
    {
        Assert.Equal(expected, RunHistoryText.Work(new WorkProgress(done, total, failed)));
    }



    [Theory]
    [InlineData(9, 2, "9 sent \u00b7 2 failed")]
    [InlineData(11, 0, "11 sent")]
    [InlineData(0, 3, "0 sent \u00b7 3 failed")]
    [InlineData(1, 0, "1 sent")]
    [InlineData(0, 0, "none")]
    public void Digests_when_read_says_how_many_went_and_how_many_did_not(int sent, int failed, string expected)
    {
        var run = Run() with { SentDigestCount = sent, FailedDigestCount = failed };

        Assert.Equal(expected, RunHistoryText.Digests(run));
    }



    [Fact]
    public void Pace_when_read_is_seconds_per_lookup_to_a_tenth()
    {
        Assert.Equal("11.6 s per lookup", RunHistoryText.Pace(11.64m));
    }



    [Fact]
    public void Pace_when_nothing_was_done_is_null()
    {
        Assert.Null(RunHistoryText.Pace(null));
    }



    private static RunHistoryResponse Run()
    {
        return new RunHistoryResponse
        (
            Guid.Parse("96000000-0000-4000-8000-000000000001"),
            "scheduled",
            StartedUtc,
            ResumedUtc: null,
            RunStatus.Complete,
            DurationMinutes: 41,
            new WorkProgress(212, 212, 0),
            new WorkProgress(38, 38, 0),
            SentDigestCount: 9,
            FailedDigestCount: 0,
            SecondsPerLookup: 11.6m,
            Note: null
        );
    }
}
