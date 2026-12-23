using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreAdminListTests
{
    private static readonly Guid Alex = Guid.Parse("79000000-0000-4000-8000-000000000001");

    private static readonly Guid Robin = Guid.Parse("79000000-0000-4000-8000-000000000002");

    private static readonly Guid Target = Guid.Parse("79000000-0000-4000-8000-000000000010");

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 7, 15, 0, TimeSpan.Zero);

    private static readonly IssueKind[] Kinds = [IssueKind.AllDeliveriesFailed];

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task ListOpenAsync_when_an_Admin_issue_is_open_lists_it_for_that_Admin_only()
    {
        _store.HoldAdmins(Alex);
        await _store.RaiseForAdminsAsync(Issue(Guid.Empty), CancellationToken.None);

        var alexs = await _store.ListOpenAsync(Alex, Kinds, CancellationToken.None);
        var robins = await _store.ListOpenAsync(Robin, Kinds, CancellationToken.None);

        var listed = Assert.Single(alexs);
        Assert.Equal((IssueKind.AllDeliveriesFailed, Target), (listed.Kind, listed.TargetId));
        Assert.Empty(robins);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_the_issue_is_an_open_Admin_issue_acknowledges_it()
    {
        _store.HoldAdmins(Alex);
        await _store.RaiseForAdminsAsync(Issue(Guid.Empty), CancellationToken.None);
        var listed = Assert.Single(await _store.ListOpenAsync(Alex, Kinds, CancellationToken.None));

        var acknowledged = await _store.AcknowledgeAsync(Alex, listed.Id, Kinds, Now, CancellationToken.None);

        Assert.Equal(Now, acknowledged?.AcknowledgedUtc);
        Assert.Equal(0, await _store.AcknowledgeAllAsync(Alex, Kinds, Now, CancellationToken.None));
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_an_Admin_already_has_the_issue_open_skips_that_Admin()
    {
        _store.HoldAdmins(Alex, Robin);
        await _store.RaiseAsync(Issue(Alex), CancellationToken.None);

        var raised = await _store.RaiseForAdminsAsync(Issue(Guid.Empty), CancellationToken.None);

        Assert.Equal(1, raised);
        Assert.Equal([Robin], _store.OpenForAdmins.Select(issue => issue.UserId));
        Assert.Single(await _store.ListOpenAsync(Alex, Kinds, CancellationToken.None));
    }



    [Fact]
    public async Task RaiseAsync_when_the_person_has_the_issue_open_as_an_Admin_raises_nothing()
    {
        _store.HoldAdmins(Alex);
        await _store.RaiseForAdminsAsync(Issue(Guid.Empty), CancellationToken.None);

        var raised = await _store.RaiseAsync(Issue(Alex), CancellationToken.None);

        Assert.False(raised);
        Assert.Empty(_store.Open);
        Assert.Empty(_store.Raised);
    }



    private static NewIssue Issue(Guid userId)
    {
        return new NewIssue
        {
            UserId = userId,
            Kind = IssueKind.AllDeliveriesFailed,
            TargetId = Target,
            Subject = "Every digest of the last send failed.",
            ResolvesWhen = "A digest is delivered.",
            RaisedUtc = Now,
        };
    }
}
