using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Issues;

/// <summary>
/// Which Open issues an Admin may resolve by hand, the permission that allows it and the errors it
/// answers with (Barefoot#1028).
/// </summary>
public sealed class IssueResolveByHandTests
{
    [Fact]
    public void ResolvableByHand_when_read_holds_only_the_airfare_below_zero_and_the_price_above_the_cap()
    {
        Assert.Equal([IssueKind.NegativeFareStored, IssueKind.PriceOverCap], IssueKinds.ResolvableByHand);
    }



    [Fact]
    public void ResolvableByHand_when_read_holds_only_Admin_only_kinds()
    {
        Assert.All(IssueKinds.ResolvableByHand, kind => Assert.Contains(kind, IssueKinds.AdminOnly));
    }



    [Fact]
    public void ResolvesItself_when_formatted_is_a_409_warning_that_names_the_issue_and_what_resolves_it()
    {
        Assert.Equal("issue.resolves_itself", IssueErrors.ResolvesItself.Name);
        Assert.Equal(409, IssueErrors.ResolvesItself.Status);
        Assert.Equal(ErrorSeverity.Warning, IssueErrors.ResolvesItself.Severity);
        Assert.Equal
        (
            "Issue 7 clears on its own, so it cannot be resolved by hand. A digest is delivered.",
            IssueErrors.ResolvesItself.Format(7, "A digest is delivered.")
        );
    }



    [Fact]
    public void NoteTooLong_when_formatted_is_a_422_warning_that_gives_the_limit_of_500()
    {
        Assert.Equal("issue.note_too_long", IssueErrors.NoteTooLong.Name);
        Assert.Equal(422, IssueErrors.NoteTooLong.Status);
        Assert.Equal(ErrorSeverity.Warning, IssueErrors.NoteTooLong.Severity);
        Assert.Equal(500, IssueErrors.MaxNoteLength);
        Assert.Equal("A note is at most 500 characters.", IssueErrors.NoteTooLong.Format(IssueErrors.MaxNoteLength));
    }



    [Fact]
    public void ResolveIssues_when_read_is_named_and_held_by_the_Admin_alone()
    {
        Assert.Equal("issues.resolve", Permissions.ResolveIssues.Name);
        Assert.Contains(Permissions.ResolveIssues, Permissions.All);
        Assert.Equal
        (
            [AppRoles.Admin],
            AppRoles.All.Where(role => RolePermissions.Grants([role], Permissions.ResolveIssues))
        );
    }
}
