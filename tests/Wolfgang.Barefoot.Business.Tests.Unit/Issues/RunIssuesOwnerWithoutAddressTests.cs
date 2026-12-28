using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Issues;

/// <summary>
/// The owner of a search with no sign-in address is told its digests are not e-mailed to them
/// (Barefoot#889).
/// </summary>
public sealed class RunIssuesOwnerWithoutAddressTests
{
    private static readonly Guid Owner = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Target = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public void OwnerWithoutAddress_when_given_a_search_names_it_and_says_what_clears_the_issue()
    {
        var issue = RunIssues.OwnerWithoutAddress(Owner, Target, " Winter week ", Now);

        Assert.Equal(Owner, issue.UserId);
        Assert.Equal(IssueKind.OwnerWithoutAddress, issue.Kind);
        Assert.Equal("Digests of \"Winter week\" are not e-mailed to you: your account has no e-mail address.", issue.Subject);
        Assert.Equal("A digest of the search is made while your account has an e-mail address.", issue.ResolvesWhen);
        Assert.Equal(Target, issue.TargetId);
        Assert.Equal(Now, issue.RaisedUtc);
    }



    [Fact]
    public void OwnerWithoutAddress_when_the_name_is_long_clips_the_subject()
    {
        var issue = RunIssues.OwnerWithoutAddress(Owner, Target, new string('a', 300), Now);

        Assert.Equal(RunIssues.MaxSubjectLength, issue.Subject.Length);
        Assert.EndsWith("…", issue.Subject, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void OwnerWithoutAddress_when_the_name_is_blank_throws(string name)
    {
        Assert.Throws<ArgumentException>("searchName", () => RunIssues.OwnerWithoutAddress(Owner, Target, name, Now));
    }
}
