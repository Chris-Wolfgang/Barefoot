using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Dashboard;

/// <summary>
/// A failed run the worker stopped gives an Editor a plain note on what went wrong with the site,
/// never the worker's own reason (DESIGN §12; Barefoot#78).
/// </summary>
public sealed class FailedRunNotesTests
{
    private const string Reason = "The site answered 429 five times.";



    [Theory]
    [InlineData(AbortKind.SiteNotResponding, "The site is down or not responding.")]
    [InlineData(AbortKind.SiteBlocked, "The site blocked our requests.")]
    [InlineData(AbortKind.SiteChanged, "The site has changed and the site reader needs an update.")]
    public void Of_when_the_kind_is_known_gives_its_plain_note(AbortKind kind, string note)
    {
        Assert.Equal(note, FailedRunNotes.Of(kind));
    }



    [Fact]
    public void Of_when_there_is_no_kind_says_the_run_stopped_early()
    {
        Assert.Equal("The run stopped early.", FailedRunNotes.Of(null));
    }



    [Fact]
    public void Of_when_the_kind_is_one_this_build_does_not_know_says_the_run_stopped_early()
    {
        Assert.Equal(FailedRunNotes.StoppedEarly, FailedRunNotes.Of((AbortKind)99));
    }



    [Theory]
    [InlineData(AbortKind.SiteNotResponding)]
    [InlineData(AbortKind.SiteBlocked)]
    [InlineData(AbortKind.SiteChanged)]
    public void RowOf_when_the_worker_stopped_a_failed_run_gives_the_note_of_its_kind_and_never_the_reason(AbortKind kind)
    {
        var row = RecentResults.RowOf(Failed() with { AbortReason = Reason, AbortKind = kind }, summary: null);

        Assert.Equal((RecentResultStatus.Failed, FailedRunNotes.Of(kind)), (row.Status, row.Note));
    }



    [Fact]
    public void RowOf_when_the_worker_stopped_a_failed_run_without_a_kind_says_it_stopped_early()
    {
        var row = RecentResults.RowOf(Failed() with { AbortReason = Reason }, summary: null);

        Assert.Equal(FailedRunNotes.StoppedEarly, row.Note);
    }



    [Fact]
    public void RowOf_when_a_failed_run_was_not_stopped_by_the_worker_gives_no_note()
    {
        var row = RecentResults.RowOf(Failed() with { AbortKind = AbortKind.SiteBlocked }, summary: null);

        Assert.Equal((RecentResultStatus.Failed, (string?)null), (row.Status, row.Note));
    }



    [Fact]
    public void RowOf_when_a_failed_search_was_left_out_gives_the_skip_reason()
    {
        var row = RecentResults.RowOf(Failed() with { AbortReason = Reason, AbortKind = AbortKind.SiteBlocked, SkipReason = "window passed" }, summary: null);

        Assert.Equal((RecentResultStatus.Skipped, "window passed"), (row.Status, row.Note));
    }



    private static SearchRunFacts Failed()
    {
        return new SearchRunFacts
        {
            SearchId = Guid.Parse("40000000-0000-4000-8000-000000000010"),
            SearchName = "Winter week",
            NightCount = 7,
            AdultCount = 2,
            RunId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            SearchRunId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RunStartedUtc = new DateTimeOffset(2027, 3, 1, 6, 0, 0, TimeSpan.Zero),
            Outcome = RunStatus.Failed,
        };
    }
}
