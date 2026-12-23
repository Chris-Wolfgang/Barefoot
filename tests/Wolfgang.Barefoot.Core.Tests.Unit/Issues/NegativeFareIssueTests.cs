using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Issues;

/// <summary>
/// The Admin-only issue for a run that stored an airfare below zero names the run, the room and
/// both amounts (Barefoot#897).
/// </summary>
public sealed class NegativeFareIssueTests
{
    private static readonly Guid Run = Guid.Parse("0a1b2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d");

    private static readonly DateTimeOffset Raised = new(2026, 11, 4, 6, 41, 0, TimeSpan.Zero);



    [Fact]
    public void Of_when_given_a_lookup_that_stored_airfares_below_zero_names_the_run_the_room_and_both_amounts()
    {
        var issue = NegativeFareIssue.Of(Run, " BV ", 3950m, 4000.5m, 2, Raised);

        Assert.Equal(Guid.Empty, issue.UserId);
        Assert.Equal(IssueKind.NegativeFareStored, issue.Kind);
        Assert.Equal
        (
            "A run stored 2 airfare(s) below zero: the total with flights, 3950.00, was less than the BV room alone, 4000.50.",
            issue.Subject
        );
        Assert.Equal("Nothing clears it on its own: look into the run's room and flight lookups.", issue.ResolvesWhen);
        Assert.Equal(Run, issue.TargetId);
        Assert.Equal(Raised, issue.RaisedUtc);
    }



    [Fact]
    public void Of_when_the_subject_would_be_too_long_clips_it_with_an_ellipsis()
    {
        var issue = NegativeFareIssue.Of(Run, new string('X', 300), 1m, 2m, 1, Raised);

        Assert.Equal(NegativeFareIssue.MaxSubjectLength, issue.Subject.Length);
        Assert.EndsWith("X…", issue.Subject, StringComparison.Ordinal);
    }



    [Fact]
    public void Of_when_the_subject_just_fits_keeps_it_whole()
    {
        var fixedPart = NegativeFareIssue.Of(Run, "X", 1m, 2m, 1, Raised).Subject.Length - 1;
        var code = new string('X', NegativeFareIssue.MaxSubjectLength - fixedPart);

        var issue = NegativeFareIssue.Of(Run, code, 1m, 2m, 1, Raised);

        Assert.Equal(NegativeFareIssue.MaxSubjectLength, issue.Subject.Length);
        Assert.EndsWith("room alone, 2.00.", issue.Subject, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Of_when_the_room_code_is_blank_throws(string? code)
    {
        Assert.ThrowsAny<ArgumentException>(() => NegativeFareIssue.Of(Run, code!, 1m, 2m, 1, Raised));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Of_when_the_count_is_not_above_zero_throws(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>("count", () => NegativeFareIssue.Of(Run, "BV", 1m, 2m, count, Raised));
    }
}
