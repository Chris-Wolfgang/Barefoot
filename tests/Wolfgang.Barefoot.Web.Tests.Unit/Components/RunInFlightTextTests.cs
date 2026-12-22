using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="RunInFlightText"/>: the words of the card of the run in flight (Barefoot#117).
/// </summary>
public sealed class RunInFlightTextTests
{
    private static readonly DateTimeOffset Started = new(2026, 11, 7, 6, 0, 0, TimeSpan.Zero);



    [Fact]
    public void Started_when_given_an_offset_says_the_time_in_utc()
    {
        Assert.Equal("7 Nov 2026, 06:00 UTC", RunInFlightText.Started(Started.ToOffset(TimeSpan.FromHours(-5))));
    }



    [Theory]
    [InlineData(0, "0 s so far")]
    [InlineData(59, "59 s so far")]
    [InlineData(60, "1 min so far")]
    [InlineData(1_560, "26 min so far")]
    [InlineData(3_599, "59 min so far")]
    [InlineData(3_600, "1 h 0 min so far")]
    [InlineData(3_900, "1 h 5 min so far")]
    [InlineData(-5, "0 s so far")]
    public void SoFar_when_time_has_passed_says_how_long_in_the_largest_unit(int seconds, string expected)
    {
        Assert.Equal(expected, RunInFlightText.SoFar(Started, Started.AddSeconds(seconds)));
    }



    [Fact]
    public void LastSeen_when_a_worker_claimed_names_it_and_how_long_ago()
    {
        var run = Run(worker: "NUC", lastClaim: Started.AddMinutes(10));

        Assert.Equal("NUC \u00b7 last claim 8 s ago", RunInFlightText.LastSeen(run, Started.AddMinutes(10).AddSeconds(8)));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void LastSeen_when_the_worker_is_unnamed_says_only_how_long_ago(string? worker)
    {
        var run = Run(worker, lastClaim: Started);

        Assert.Equal("last claim 2 min ago", RunInFlightText.LastSeen(run, Started.AddMinutes(2)));
    }



    [Fact]
    public void LastSeen_when_nothing_was_claimed_says_so()
    {
        Assert.Equal("Nothing claimed yet", RunInFlightText.LastSeen(Run("NUC", lastClaim: null), Started));
    }



    [Fact]
    public void LastSeen_when_the_run_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => RunInFlightText.LastSeen(null!, Started));
    }



    [Fact]
    public void Done_when_given_work_says_done_of_total_with_separators()
    {
        Assert.Equal("1,132 of 2,212", RunInFlightText.Done(new WorkProgress(1_132, 2_212, 0)));
    }



    [Fact]
    public void Note_when_some_failed_says_how_many()
    {
        Assert.Equal("2 failed", RunInFlightText.Note(new WorkProgress(5, 10, 2), waitsFor: null));
    }



    [Fact]
    public void Note_when_flight_sets_wait_for_unfinished_lookups_says_when_they_start()
    {
        Assert.Equal("start when room lookups finish", RunInFlightText.Note(new WorkProgress(0, 38, 0), new WorkProgress(131, 132, 0)));
    }



    [Theory]
    [InlineData(1, 132)]
    [InlineData(0, 131)]
    public void Note_when_nothing_is_to_add_is_null(int flightSetsDone, int lookupsDone)
    {
        Assert.Null(RunInFlightText.Note(new WorkProgress(flightSetsDone, 38, 0), new WorkProgress(lookupsDone, 131, 0)));
    }



    [Fact]
    public void Note_when_the_work_waits_for_none_is_null()
    {
        Assert.Null(RunInFlightText.Note(new WorkProgress(0, 10, 0), waitsFor: null));
    }



    [Theory]
    [InlineData(132, 212, 62)]
    [InlineData(0, 38, 0)]
    [InlineData(38, 38, 100)]
    [InlineData(0, 0, 0)]
    [InlineData(50, 40, 100)]
    [InlineData(-1, 10, 0)]
    public void Percent_when_given_work_is_the_share_done_from_0_to_100(int done, int total, int expected)
    {
        Assert.Equal(expected, RunInFlightText.Percent(new WorkProgress(done, total, 0)));
    }



    [Theory]
    [InlineData(SearchRunStage.NotSet, "Not started", "searches-neutral")]
    [InlineData(SearchRunStage.Exploded, "Exploded", "searches-neutral")]
    [InlineData(SearchRunStage.Downloaded, "Downloaded", "searches-ok")]
    [InlineData(SearchRunStage.Aggregated, "Aggregated", "searches-ok")]
    [InlineData(SearchRunStage.Emailed, "Emailed", "searches-ok")]
    public void Stage_when_given_a_stage_names_it_and_its_class(SearchRunStage stage, string text, string css)
    {
        Assert.Equal(text, RunInFlightText.Stage(stage));
        Assert.Equal(css, RunInFlightText.StageClass(stage));
    }



    [Theory]
    [InlineData(1, "Low")]
    [InlineData(25, "Below normal")]
    [InlineData(50, "Normal")]
    [InlineData(75, "Above normal")]
    [InlineData(99, "High")]
    [InlineData(60, "Normal")]
    public void RunOrder_when_given_a_stored_value_names_its_step(int runOrder, string expected)
    {
        Assert.Equal(expected, RunInFlightText.RunOrder(runOrder));
    }



    [Fact]
    public void Done_when_the_work_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => RunInFlightText.Done(null!));
        Assert.Throws<ArgumentNullException>(() => RunInFlightText.Note(null!, waitsFor: null));
        Assert.Throws<ArgumentNullException>(() => RunInFlightText.Percent(null!));
    }



    private static RunProgressResponse Run(string? worker, DateTimeOffset? lastClaim)
    {
        var none = new WorkProgress(0, 0, 0);

        return new RunProgressResponse(Guid.NewGuid(), "scheduled", Started, worker, lastClaim, none, none, []);
    }
}
