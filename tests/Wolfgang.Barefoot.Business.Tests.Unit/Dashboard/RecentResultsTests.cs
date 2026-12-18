using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Dashboard;

/// <summary>
/// A row of the Dashboard's Recent results list says how one search fared on one run
/// (DESIGN §12; Barefoot#112).
/// </summary>
public sealed class RecentResultsTests
{
    private static readonly Guid Part = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private static readonly ResultSummaryResponse Summary = new
    (
        MatchCount: 3,
        FoundCount: 4,
        CheapestRoomAmount: 4000m,
        new CheapestTotalResponse(4800m, "North Bay", new DateOnly(2027, 2, 15), AirportCode: null),
        ChangeAmount: -100m,
        PreviousCapturedUtc: Started.AddDays(-7),
        OfflineResorts: []
    );



    [Fact]
    public void RowOf_when_the_run_is_over_gives_the_total_the_change_and_the_duration()
    {
        var facts = Facts(RunStatus.Complete) with
        {
            ChildCount = 1,
            InfantCount = 2,
            IncludeFlights = true,
            LookupCount = 4,
            DoneLookupCount = 4,
            FailedLookupCount = 1,
            LastCapturedUtc = Started.AddSeconds(61),
            DigestSentUtc = Started.AddHours(1),
        };

        Assert.Equal
        (
            new RecentResultResponse
            (
                facts.SearchId,
                "Winter week",
                7,
                2,
                1,
                2,
                IncludeFlights: true,
                Part,
                Started,
                DurationMinutes: 2,
                RecentResultStatus.Complete,
                DoneLookupCount: 4,
                LookupCount: 4,
                FailedLookupCount: 1,
                Note: null,
                CheapestTotalAmount: 4800m,
                ChangeAmount: -100m,
                DigestSentUtc: Started.AddHours(1)
            ),
            RecentResults.RowOf(facts, Summary)
        );
    }



    [Fact]
    public void RowOf_when_the_run_is_in_progress_gives_the_total_so_far_but_no_change_or_duration()
    {
        var row = RecentResults.RowOf(Facts(RunStatus.InProgress) with { DoneLookupCount = 1, LastCapturedUtc = Started.AddMinutes(3) }, Summary);

        Assert.Equal((RecentResultStatus.InProgress, 4800m), (row.Status, row.CheapestTotalAmount));
        Assert.Null(row.ChangeAmount);
        Assert.Null(row.DurationMinutes);
    }



    [Fact]
    public void RowOf_when_the_search_was_left_out_has_no_part_total_or_duration_and_gives_the_reason()
    {
        var row = RecentResults.RowOf(Facts(RunStatus.Complete) with { SkipReason = "window passed", LastCapturedUtc = Started.AddMinutes(3) }, summary: null);

        Assert.Equal((RecentResultStatus.Skipped, "window passed"), (row.Status, row.Note));
        Assert.Null(row.SearchRunId);
        Assert.Null(row.DurationMinutes);
        Assert.Null(row.CheapestTotalAmount);
        Assert.Null(row.ChangeAmount);
    }



    [Fact]
    public void RowOf_when_a_failed_run_left_the_search_out_gives_the_skip_reason_as_the_note()
    {
        var row = RecentResults.RowOf(Facts(RunStatus.Failed) with { SkipReason = "window passed", AbortReason = "site unavailable" }, summary: null);

        Assert.Equal("window passed", row.Note);
    }



    [Fact]
    public void RowOf_when_the_run_failed_gives_a_plain_note_and_not_its_reason()
    {
        var row = RecentResults.RowOf(Facts(RunStatus.Failed) with { AbortReason = "The site answered 429 five times.", AbortKind = AbortKind.SiteBlocked }, summary: null);

        Assert.Equal((RecentResultStatus.Failed, FailedRunNotes.SiteBlocked), (row.Status, row.Note));
    }



    [Fact]
    public void RowOf_when_the_run_was_incomplete_gives_no_note_even_when_the_run_stopped()
    {
        var row = RecentResults.RowOf(Facts(RunStatus.Incomplete) with { AbortReason = "site unavailable" }, Summary);

        Assert.Equal(RecentResultStatus.Incomplete, row.Status);
        Assert.Null(row.Note);
    }



    [Theory]
    [InlineData(-30, 0)]
    [InlineData(0, 0)]
    [InlineData(60, 1)]
    [InlineData(61, 2)]
    public void RowOf_when_the_last_lookup_was_captured_rounds_the_duration_up_to_whole_minutes(int seconds, int minutes)
    {
        var row = RecentResults.RowOf(Facts(RunStatus.Complete) with { LastCapturedUtc = Started.AddSeconds(seconds) }, Summary);

        Assert.Equal(minutes, row.DurationMinutes);
    }



    [Fact]
    public void RowOf_when_no_lookup_was_captured_has_no_duration()
    {
        Assert.Null(RecentResults.RowOf(Facts(RunStatus.Complete), Summary).DurationMinutes);
    }



    [Theory]
    [InlineData(RunStatus.InProgress, 0, RecentResultStatus.Queued)]
    [InlineData(RunStatus.InProgress, 1, RecentResultStatus.InProgress)]
    [InlineData(RunStatus.Complete, 0, RecentResultStatus.Complete)]
    [InlineData(RunStatus.Incomplete, 3, RecentResultStatus.Incomplete)]
    [InlineData(RunStatus.Failed, 2, RecentResultStatus.Failed)]
    public void StatusOf_when_the_search_was_looked_up_follows_its_outcome(RunStatus outcome, int done, RecentResultStatus expected)
    {
        Assert.Equal(expected, RecentResults.StatusOf(Facts(outcome) with { DoneLookupCount = done }));
    }



    [Fact]
    public void RowOf_when_given_no_facts_throws()
    {
        Assert.Throws<ArgumentNullException>("facts", () => RecentResults.RowOf(null!, Summary));
    }



    private static SearchRunFacts Facts(RunStatus outcome)
    {
        return new SearchRunFacts
        {
            SearchId = Guid.Parse("40000000-0000-4000-8000-000000000010"),
            SearchName = "Winter week",
            NightCount = 7,
            AdultCount = 2,
            RunId = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            SearchRunId = Part,
            RunStartedUtc = Started,
            Outcome = outcome,
        };
    }
}
