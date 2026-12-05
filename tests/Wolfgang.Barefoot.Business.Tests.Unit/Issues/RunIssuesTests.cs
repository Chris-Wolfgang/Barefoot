using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Issues;

/// <summary>
/// A run tells the owner of a search when its one-time window has passed and when one of its
/// resorts is offline, and says what clears each (DESIGN §4; ADR 0008 §7).
/// </summary>
public sealed class RunIssuesTests
{
    private static readonly Guid Owner = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Target = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public void WindowPassed_when_given_a_search_names_it_and_says_what_clears_the_issue()
    {
        var issue = RunIssues.WindowPassed(Owner, Target, " Winter week ", Now);

        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(IssueKind.WindowPassed, issue.Kind);
        Assert.Equal("The check-in window of \"Winter week\" has passed, and the search is no longer run.", issue.Subject);
        Assert.Equal("Set a new check-in window and activate the search again.", issue.ResolvesWhen);
        Assert.Equal(Target, issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
    }



    [Fact]
    public void DeliveryFailed_when_given_a_search_names_it_and_says_what_clears_the_issue()
    {
        var issue = RunIssues.DeliveryFailed(Owner, Target, " Winter week ", Now);

        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(IssueKind.DeliveryFailed, issue.Kind);
        Assert.Equal("A digest of \"Winter week\" could not be delivered.", issue.Subject);
        Assert.Equal("A digest of the search is delivered.", issue.ResolvesWhen);
        Assert.Equal(Target, issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
        Assert.Throws<ArgumentException>("searchName", () => RunIssues.DeliveryFailed(Owner, Target, " ", Now));
    }



    [Fact]
    public void ResortOffline_when_given_a_resort_names_it_and_says_what_clears_the_issue()
    {
        var issue = RunIssues.ResortOffline(Owner, Target, " Example Bay Resort ", Now);

        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(IssueKind.ResortOffline, issue.Kind);
        Assert.Equal("Example Bay Resort is offline on the booking site and is skipped in your searches.", issue.Subject);
        Assert.Equal("The booking site lists the resort again.", issue.ResolvesWhen);
        Assert.Equal(Target, issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
    }



    [Theory]
    [InlineData(130, 200, false)]
    [InlineData(131, 200, true)]
    [InlineData(400, 200, true)]
    public void WindowPassed_when_the_name_is_long_keeps_the_subject_within_what_is_stored
    (
        int nameLength,
        int expectedLength,
        bool isClipped
    )
    {
        var issue = RunIssues.WindowPassed(Owner, Target, new string('x', nameLength), Now);

        Assert.Equal(expectedLength, issue.Subject.Length);
        Assert.Equal(isClipped, issue.Subject.EndsWith('…'));
        Assert.StartsWith("The check-in window of \"xxx", issue.Subject, StringComparison.Ordinal);
    }



    [Fact]
    public void ResortOffline_when_the_name_is_long_keeps_the_subject_within_what_is_stored()
    {
        var issue = RunIssues.ResortOffline(Owner, Target, new string('x', 300), Now);

        Assert.Equal(RunIssues.MaxSubjectLength, issue.Subject.Length);
        Assert.EndsWith("x…", issue.Subject, StringComparison.Ordinal);
    }



    [Fact]
    public void WindowPassed_when_the_name_is_missing_throws()
    {
        Assert.Throws<ArgumentException>("searchName", () => RunIssues.WindowPassed(Owner, Target, " ", Now));
        Assert.Throws<ArgumentNullException>("searchName", () => RunIssues.WindowPassed(Owner, Target, null!, Now));
    }



    [Fact]
    public void ResortOffline_when_the_name_is_missing_throws()
    {
        Assert.Throws<ArgumentException>("resortName", () => RunIssues.ResortOffline(Owner, Target, " ", Now));
        Assert.Throws<ArgumentNullException>("resortName", () => RunIssues.ResortOffline(Owner, Target, null!, Now));
    }
}
