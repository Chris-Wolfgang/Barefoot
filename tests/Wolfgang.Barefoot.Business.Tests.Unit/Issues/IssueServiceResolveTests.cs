using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Issues;

/// <summary>
/// An Admin resolves by hand an Open issue that nothing resolves on its own (ADR 0008 §7;
/// Barefoot#1028).
/// </summary>
public sealed class IssueServiceResolveTests
{
    private static readonly Guid Ada = Guid.Parse("74100000-0000-4000-8000-000000000001");

    private static readonly Guid Bea = Guid.Parse("74100000-0000-4000-8000-000000000002");

    private static readonly Guid Run = Guid.Parse("74100000-0000-4000-8000-0000000000a1");

    private static readonly Guid OtherRun = Guid.Parse("74100000-0000-4000-8000-0000000000a2");

    private static readonly DateTimeOffset Raised = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();

    private readonly FakeTimeProvider _clock = TestClock.At(Raised.AddDays(1));

    private readonly TestCaller _caller = new() { PersonId = Ada, Roles = [AppRoles.Admin] };



    public IssueServiceResolveTests()
    {
        _store.HoldAdmins(Ada, Bea);
    }



    [Fact]
    public async Task ResolveAsync_when_an_Admin_resolves_a_negative_fare_issue_it_leaves_every_Admins_list()
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();

        var open = await Service().ResolveAsync(issue.Id, new ResolveIssueRequest(null), CancellationToken.None);

        Assert.Empty(open);
        Assert.Empty(_store.OpenForAdmins);
    }



    [Fact]
    public async Task ResolveAsync_when_an_Admin_resolves_records_who_when_the_note_and_how_many_it_took()
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();

        await Service().ResolveAsync(issue.Id, new ResolveIssueRequest("  The site's sale price; checked the run.  "), CancellationToken.None);

        Assert.Equal
        (
            new InMemoryIssueStore.HandResolve(IssueKind.NegativeFareStored, Run, Ada, "The site's sale price; checked the run.", _clock.GetUtcNow(), 2),
            Assert.Single(_store.ResolvedByHand)
        );
    }



    [Fact]
    public async Task ResolveAsync_when_the_note_is_blank_stores_no_note()
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();

        await Service().ResolveAsync(issue.Id, new ResolveIssueRequest("   "), CancellationToken.None);

        Assert.Null(Assert.Single(_store.ResolvedByHand).Note);
    }



    [Fact]
    public async Task ResolveAsync_when_the_note_is_at_the_limit_stores_it()
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();
        var note = new string('n', IssueErrors.MaxNoteLength);

        await Service().ResolveAsync(issue.Id, new ResolveIssueRequest(note), CancellationToken.None);

        Assert.Equal(note, Assert.Single(_store.ResolvedByHand).Note);
    }



    [Fact]
    public async Task ResolveAsync_when_the_note_is_too_long_is_refused_and_resolves_nothing()
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => Service().ResolveAsync(issue.Id, new ResolveIssueRequest(new string('n', IssueErrors.MaxNoteLength + 1)), CancellationToken.None)
        );

        Assert.Same(IssueErrors.NoteTooLong, refusal.Code);
        Assert.Contains("500", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(_store.ResolvedByHand);
    }



    [Fact]
    public async Task ResolveAsync_when_other_issues_are_open_lists_them_and_leaves_them_open()
    {
        await RaiseNegativeFareAsync(Run);
        await RaiseNegativeFareAsync(OtherRun);
        var open = await Service().ListAsync(CancellationToken.None);
        var resolved = open.Single(issue => issue.TargetId == Run);

        var after = await Service().ResolveAsync(resolved.Id, new ResolveIssueRequest(null), CancellationToken.None);

        Assert.Equal([OtherRun], after.Select(issue => issue.TargetId));
        Assert.Equal([OtherRun, OtherRun], _store.OpenForAdmins.Select(issue => issue.TargetId));
    }



    [Theory]
    [InlineData(IssueKind.AllDeliveriesFailed)]
    [InlineData(IssueKind.AirportWithoutTimeZone)]
    [InlineData(IssueKind.DeliveryFailed)]
    [InlineData(IssueKind.WindowPassed)]
    [InlineData(IssueKind.ResortOffline)]
    public async Task ResolveAsync_when_the_kind_resolves_itself_is_refused_with_what_resolves_it(IssueKind kind)
    {
        await _store.RaiseAsync(Issue(Ada, kind, Run), CancellationToken.None);
        var issue = await OnlyIssueAsync();

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().ResolveAsync(issue.Id, new ResolveIssueRequest(null), CancellationToken.None));

        Assert.Same(IssueErrors.ResolvesItself, refusal.Code);
        Assert.Contains(issue.Id.ToString(), refusal.Message, StringComparison.Ordinal);
        Assert.Contains("It is put right.", refusal.Message, StringComparison.Ordinal);
        Assert.Empty(_store.ResolvedByHand);
        Assert.Single(_store.Open);
    }



    [Theory]
    [InlineData(AppRoles.Editor)]
    [InlineData(AppRoles.Viewer)]
    [InlineData(AppRoles.Scraper)]
    [InlineData(AppRoles.DigestSender)]
    public async Task ResolveAsync_when_the_caller_is_not_an_Admin_is_refused_as_forbidden(string role)
    {
        await RaiseNegativeFareAsync(Run);
        var issue = await OnlyIssueAsync();
        _caller.Roles = [role];

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().ResolveAsync(issue.Id, new ResolveIssueRequest(null), CancellationToken.None));

        Assert.Same(GeneralErrors.Forbidden, refusal.Code);
        Assert.Empty(_store.ResolvedByHand);
        Assert.Equal(2, _store.OpenForAdmins.Count);
    }



    [Fact]
    public async Task ResolveAsync_when_the_issue_is_not_one_of_the_callers_is_refused_as_not_found()
    {
        await RaiseNegativeFareAsync(Run);
        _caller.PersonId = Bea;
        var beas = await OnlyIssueAsync();
        _caller.PersonId = Ada;
        var missing = Guid.Parse("74100000-0000-4000-8000-0000000000ff");

        var someoneElses = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().ResolveAsync(beas.Id, new ResolveIssueRequest(null), CancellationToken.None));
        var unknown = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().ResolveAsync(missing, new ResolveIssueRequest(null), CancellationToken.None));

        Assert.All([someoneElses, unknown], refusal => Assert.Same(IssueErrors.NotFound, refusal.Code));
        Assert.Contains(missing.ToString(), unknown.Message, StringComparison.Ordinal);
        Assert.Empty(_store.ResolvedByHand);
    }



    [Fact]
    public async Task ResolveAsync_when_the_caller_is_not_a_person_is_refused_as_not_signed_in()
    {
        _caller.PersonId = null;

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().ResolveAsync(Guid.Empty, new ResolveIssueRequest(null), CancellationToken.None));

        Assert.Same(GeneralErrors.NotSignedIn, refusal.Code);
    }



    [Fact]
    public async Task ResolveAsync_when_given_no_request_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => Service().ResolveAsync(Guid.Empty, null!, CancellationToken.None));
    }



    private IssueService Service()
    {
        return new IssueService(_store, _caller, _clock);
    }



    private async Task<OpenIssueResponse> OnlyIssueAsync()
    {
        return (await Service().ListAsync(CancellationToken.None))[0];
    }



    private Task<int> RaiseNegativeFareAsync(Guid runId)
    {
        return _store.RaiseForAdminsAsync(NegativeFareIssue.Of(runId, "LS", 900m, 1000m, 1, Raised), CancellationToken.None);
    }



    private static NewIssue Issue(Guid userId, IssueKind kind, Guid targetId)
    {
        return new NewIssue
        {
            UserId = userId,
            Kind = kind,
            Subject = kind + " happened.",
            ResolvesWhen = "It is put right.",
            TargetId = targetId,
            RaisedUtc = Raised,
        };
    }
}
