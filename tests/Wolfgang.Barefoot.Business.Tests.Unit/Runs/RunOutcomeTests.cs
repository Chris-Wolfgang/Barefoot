using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A finished run, and each search in it, ends as Complete, Incomplete or Failed (Barefoot#80).
/// </summary>
public sealed class RunOutcomeTests
{
    private static readonly Guid Mine = Guid.Parse("8c93a4b5-c6d7-4e8f-b901-a2b3c4d5e6f7");

    private static readonly Guid Theirs = Guid.Parse("9da4b5c6-d7e8-4f90-8a12-b3c4d5e6f708");



    [Fact]
    public void Of_when_every_lookup_has_a_result_is_Complete()
    {
        Assert.Equal(RunStatus.Complete, RunOutcome.Of([WorkStatus.Succeeded, WorkStatus.Succeeded]));
    }



    [Fact]
    public void Of_when_the_site_does_not_offer_a_lookup_counts_it_as_done()
    {
        Assert.Equal(RunStatus.Complete, RunOutcome.Of([WorkStatus.Succeeded, WorkStatus.NotAvailable]));
        Assert.Equal(RunStatus.Complete, RunOutcome.Of([WorkStatus.NotAvailable]));
    }



    [Fact]
    public void Of_when_there_is_no_lookup_is_Failed_and_not_Complete()
    {
        Assert.Equal(RunStatus.Failed, RunOutcome.Of([]));
    }



    [Theory]
    [InlineData(WorkStatus.Pending)]
    [InlineData(WorkStatus.Failed)]
    public void Of_when_no_lookup_is_done_is_Failed(WorkStatus status)
    {
        Assert.Equal(RunStatus.Failed, RunOutcome.Of([status]));
        Assert.Equal(RunStatus.Failed, RunOutcome.Of([WorkStatus.Pending, status, WorkStatus.Failed]));
    }



    [Theory]
    [InlineData(WorkStatus.Pending, WorkStatus.Succeeded)]
    [InlineData(WorkStatus.Failed, WorkStatus.Succeeded)]
    [InlineData(WorkStatus.Pending, WorkStatus.NotAvailable)]
    [InlineData(WorkStatus.Failed, WorkStatus.NotAvailable)]
    public void Of_when_some_lookups_are_done_and_some_are_not_is_Incomplete(WorkStatus notDone, WorkStatus done)
    {
        Assert.Equal(RunStatus.Incomplete, RunOutcome.Of([notDone, done]));
        Assert.Equal(RunStatus.Incomplete, RunOutcome.Of([done, notDone]));
        Assert.Equal(RunStatus.Incomplete, RunOutcome.Of([done, done, notDone]));
    }



    [Fact]
    public void Of_when_given_any_stored_statuses_is_never_InProgress()
    {
        WorkStatus[] stored = [WorkStatus.Pending, WorkStatus.Succeeded, WorkStatus.Failed, WorkStatus.NotAvailable];

        var outcomes = stored
            .SelectMany(first => stored.Select(second => RunOutcome.Of([first, second])))
            .Append(RunOutcome.Of([]))
            .Append(RunOutcome.Of(stored));

        Assert.DoesNotContain(RunStatus.InProgress, outcomes);
    }



    [Theory]
    [InlineData(WorkStatus.NotSet)]
    [InlineData((WorkStatus)5)]
    public void Of_when_a_status_is_not_one_a_lookup_is_stored_with_throws(WorkStatus status)
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => RunOutcome.Of([WorkStatus.Succeeded, status]));

        Assert.Equal("status", exception.ParamName);
        Assert.Equal(status, exception.ActualValue);
    }



    [Fact]
    public void Of_when_the_lookups_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("lookups", () => RunOutcome.Of(null!));
    }



    [Fact]
    public void BySearch_when_a_shared_lookup_failed_counts_it_against_every_search_that_wants_it()
    {
        WantedLookup[] wanted =
        [
            new(Mine, WorkStatus.Failed),
            new(Theirs, WorkStatus.Failed),
            new(Theirs, WorkStatus.Succeeded),
        ];

        var outcomes = RunOutcome.BySearch(wanted);

        Assert.Equal(2, outcomes.Count);
        Assert.Equal(RunStatus.Failed, outcomes[Mine]);
        Assert.Equal(RunStatus.Incomplete, outcomes[Theirs]);
    }



    [Fact]
    public void BySearch_when_the_searches_end_differently_gives_each_its_own_outcome()
    {
        WantedLookup[] wanted =
        [
            new(Mine, WorkStatus.Succeeded),
            new(Theirs, WorkStatus.Pending),
            new(Mine, WorkStatus.NotAvailable),
        ];

        var outcomes = RunOutcome.BySearch(wanted);

        Assert.Equal(RunStatus.Complete, outcomes[Mine]);
        Assert.Equal(RunStatus.Failed, outcomes[Theirs]);
    }



    [Fact]
    public void BySearch_when_nothing_is_wanted_names_no_search()
    {
        Assert.Empty(RunOutcome.BySearch([]));
    }



    [Fact]
    public void BySearch_when_the_lookups_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("wanted", () => RunOutcome.BySearch(null!));
    }



    [Theory]
    [InlineData(WorkStatus.Succeeded, true)]
    [InlineData(WorkStatus.NotAvailable, true)]
    [InlineData(WorkStatus.Pending, false)]
    [InlineData(WorkStatus.Failed, false)]
    public void IsDone_when_the_site_answered_is_true(WorkStatus status, bool expected)
    {
        Assert.Equal(expected, RunOutcome.IsDone(status));
    }



    [Fact]
    public void IsSettled_when_every_lookup_has_a_result_or_an_error_is_true()
    {
        Assert.True(RunOutcome.IsSettled([WorkStatus.Succeeded, WorkStatus.Failed, WorkStatus.NotAvailable]));
        Assert.True(RunOutcome.IsSettled([WorkStatus.Failed]));
        Assert.True(RunOutcome.IsSettled([]));
    }



    [Fact]
    public void IsSettled_when_a_lookup_still_waits_is_false()
    {
        Assert.False(RunOutcome.IsSettled([WorkStatus.Succeeded, WorkStatus.Pending]));
        Assert.False(RunOutcome.IsSettled([WorkStatus.Pending, WorkStatus.Failed]));
    }



    [Fact]
    public void IsSettled_when_a_status_is_not_one_a_lookup_is_stored_with_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>("status", () => RunOutcome.IsSettled([WorkStatus.NotSet]));
    }



    [Fact]
    public void IsSettled_when_the_lookups_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("lookups", () => RunOutcome.IsSettled(null!));
    }
}
