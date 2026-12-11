using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Issues;

/// <summary>The caller's Open issues, listed and acknowledged (ADR 0008 §7; Barefoot#114).</summary>
public sealed class IssueServiceTests
{
    private static readonly Guid Pat = Guid.Parse("74000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("74000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Raised = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();

    private readonly FakeTimeProvider _clock = TestClock.At(Raised.AddDays(1));

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };



    [Fact]
    public async Task ListAsync_when_the_caller_is_not_an_Admin_lists_their_own_issues_without_the_Admin_only_ones()
    {
        await SeedAsync();

        var open = await Service().ListAsync(CancellationToken.None);

        Assert.Equal([IssueKind.DeliveryFailed, IssueKind.WindowPassed], open.Select(issue => issue.Kind));
    }



    [Fact]
    public async Task ListAsync_when_the_caller_is_an_Admin_lists_the_Admin_only_ones_too()
    {
        await SeedAsync();
        _caller.Roles = [AppRoles.Admin];

        var open = await Service().ListAsync(CancellationToken.None);

        Assert.Equal([IssueKind.AirportWithoutTimeZone, IssueKind.DeliveryFailed, IssueKind.WindowPassed], open.Select(issue => issue.Kind));
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_the_callers_acknowledges_it_now()
    {
        await SeedAsync();
        var issue = (await Service().ListAsync(CancellationToken.None))[0];

        var acknowledged = await Service().AcknowledgeAsync(issue.Id, CancellationToken.None);

        Assert.Equal(issue with { AcknowledgedUtc = _clock.GetUtcNow() }, acknowledged);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_Admin_only_and_the_caller_is_not_an_Admin_is_refused_as_not_found()
    {
        await SeedAsync();
        _caller.Roles = [AppRoles.Admin];
        var adminOnly = (await Service().ListAsync(CancellationToken.None))[0];
        _caller.Roles = [AppRoles.Editor];

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => Service().AcknowledgeAsync(adminOnly.Id, CancellationToken.None));

        Assert.Same(IssueErrors.NotFound, refusal.Code);
        Assert.Contains(adminOnly.Id.ToString(), refusal.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task AcknowledgeAllAsync_when_called_acknowledges_every_visible_issue_and_lists_them_as_they_stand()
    {
        await SeedAsync();

        var open = await Service().AcknowledgeAllAsync(CancellationToken.None);

        Assert.Equal([IssueKind.DeliveryFailed, IssueKind.WindowPassed], open.Select(issue => issue.Kind));
        Assert.All(open, issue => Assert.Equal(_clock.GetUtcNow(), issue.AcknowledgedUtc));
        _caller.Roles = [AppRoles.Admin];
        Assert.Null((await Service().ListAsync(CancellationToken.None))[0].AcknowledgedUtc);
    }



    [Fact]
    public async Task ListAsync_when_the_caller_is_not_a_person_is_refused_as_not_signed_in_and_so_are_the_acknowledgements()
    {
        _caller.PersonId = null;
        var service = Service();

        var list = await Assert.ThrowsAsync<ErrorCodeException>(() => service.ListAsync(CancellationToken.None));
        var one = await Assert.ThrowsAsync<ErrorCodeException>(() => service.AcknowledgeAsync(Guid.Empty, CancellationToken.None));
        var all = await Assert.ThrowsAsync<ErrorCodeException>(() => service.AcknowledgeAllAsync(CancellationToken.None));

        Assert.All([list, one, all], refusal => Assert.Same(GeneralErrors.NotSignedIn, refusal.Code));
    }



    [Fact]
    public void Constructor_when_a_dependency_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new IssueService(null!, _caller, _clock));
        Assert.Throws<ArgumentNullException>("caller", () => new IssueService(_store, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new IssueService(_store, _caller, null!));
    }



    private IssueService Service()
    {
        return new IssueService(_store, _caller, _clock);
    }



    private async Task SeedAsync()
    {
        await RaiseAsync(Pat, IssueKind.WindowPassed, Raised);
        await RaiseAsync(Pat, IssueKind.DeliveryFailed, Raised.AddHours(1));
        await RaiseAsync(Pat, IssueKind.AirportWithoutTimeZone, Raised.AddHours(2));
        await RaiseAsync(Kim, IssueKind.DeliveryFailed, Raised.AddHours(3));
    }



    private Task<bool> RaiseAsync(Guid userId, IssueKind kind, DateTimeOffset raisedUtc)
    {
        return _store.RaiseAsync
        (
            new NewIssue
            {
                UserId = userId,
                Kind = kind,
                Subject = kind + " happened.",
                ResolvesWhen = "It is put right.",
                RaisedUtc = raisedUtc,
            },
            CancellationToken.None
        );
    }
}
