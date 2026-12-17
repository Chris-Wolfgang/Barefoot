using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreSurvivorTests
{
    private static readonly Guid Alex = Guid.Parse("79000000-0000-4000-8000-000000000001");

    private static readonly Guid Target = Guid.Parse("79000000-0000-4000-8000-000000000010");

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task ResolveAsync_when_an_Admin_issue_shares_only_the_kind_or_the_target_leaves_it_open()
    {
        _store.HoldAdmins(Alex);
        await _store.RaiseForAdminsAsync(Issue(IssueKind.AllDeliveriesFailed, Target), CancellationToken.None);
        await _store.RaiseForAdminsAsync(Issue(IssueKind.WindowPassed, targetId: null), CancellationToken.None);

        var resolved = await _store.ResolveAsync(IssueKind.AllDeliveriesFailed, targetId: null, Now, CancellationToken.None);

        Assert.Equal(0, resolved);
        Assert.Equal(2, _store.OpenForAdmins.Count);
    }



    private static NewIssue Issue(IssueKind kind, Guid? targetId)
    {
        return new NewIssue
        {
            UserId = Guid.Empty,
            Kind = kind,
            TargetId = targetId,
            Subject = $"{kind} happened.",
            ResolvesWhen = "It is put right.",
            RaisedUtc = Now,
        };
    }
}
