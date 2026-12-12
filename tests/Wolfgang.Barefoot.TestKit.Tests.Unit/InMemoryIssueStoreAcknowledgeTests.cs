using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreAcknowledgeTests
{
    private static readonly Guid Pat = Guid.Parse("75000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("75000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Raised = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Later = Raised.AddDays(1);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task ListOpenAsync_when_called_lists_the_persons_open_issues_of_the_kinds_given_newest_first()
    {
        await SeedAsync();

        var open = await _store.ListOpenAsync(Pat, IssueKinds.Everyone, CancellationToken.None);

        Assert.Equal([IssueKind.DeliveryFailed, IssueKind.WindowPassed], open.Select(issue => issue.Kind));
        Assert.Equal(("WindowPassed happened.", "It is put right.", (Guid?)Kim, Raised, (DateTimeOffset?)null), (open[1].Subject, open[1].ResolvesWhen, open[1].TargetId, open[1].RaisedUtc, open[1].AcknowledgedUtc));
        Assert.Equal(3, (await _store.ListOpenAsync(Pat, IssueKinds.Admin, CancellationToken.None)).Count);
    }



    [Fact]
    public async Task ListOpenAsync_when_issues_share_a_raise_time_puts_the_larger_id_first()
    {
        await RaiseAsync(Pat, IssueKind.WindowPassed, Raised);
        await RaiseAsync(Pat, IssueKind.DeliveryFailed, Raised);

        var open = await _store.ListOpenAsync(Pat, IssueKinds.Everyone, CancellationToken.None);

        Assert.True(open[0].Id.CompareTo(open[1].Id) > 0);
    }



    [Fact]
    public async Task AcknowledgeAsync_when_called_stores_the_first_time_only_and_answers_null_for_what_the_person_may_not_see()
    {
        await SeedAsync();
        var issue = (await _store.ListOpenAsync(Pat, IssueKinds.Everyone, CancellationToken.None))[0];
        var adminOnly = (await _store.ListOpenAsync(Pat, IssueKinds.Admin, CancellationToken.None))[0];

        var first = await _store.AcknowledgeAsync(Pat, issue.Id, IssueKinds.Everyone, Later, CancellationToken.None);
        var again = await _store.AcknowledgeAsync(Pat, issue.Id, IssueKinds.Everyone, Later.AddHours(1), CancellationToken.None);

        Assert.Equal(issue with { AcknowledgedUtc = Later }, first);
        Assert.Equal(first, again);
        Assert.Null(await _store.AcknowledgeAsync(Pat, adminOnly.Id, IssueKinds.Everyone, Later, CancellationToken.None));
        Assert.Null(await _store.AcknowledgeAsync(Kim, issue.Id, IssueKinds.Admin, Later, CancellationToken.None));
    }



    [Fact]
    public async Task AcknowledgeAllAsync_when_called_acknowledges_the_persons_new_issues_of_the_kinds_given()
    {
        await SeedAsync();
        var first = (await _store.ListOpenAsync(Pat, IssueKinds.Everyone, CancellationToken.None))[0];
        await _store.AcknowledgeAsync(Pat, first.Id, IssueKinds.Everyone, Raised, CancellationToken.None);

        var count = await _store.AcknowledgeAllAsync(Pat, IssueKinds.Everyone, Later, CancellationToken.None);

        var open = await _store.ListOpenAsync(Pat, IssueKinds.Admin, CancellationToken.None);
        Assert.Equal(1, count);
        Assert.Equal([null, Raised, Later], open.Select(issue => issue.AcknowledgedUtc));
    }



    [Fact]
    public async Task ListOpenAsync_when_given_no_kinds_or_cancelled_throws_and_so_do_the_acknowledgements()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => _store.ListOpenAsync(Pat, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => _store.AcknowledgeAsync(Pat, Guid.Empty, null!, Later, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("kinds", () => _store.AcknowledgeAllAsync(Pat, null!, Later, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ListOpenAsync(Pat, IssueKinds.Admin, cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.AcknowledgeAsync(Pat, Guid.Empty, IssueKinds.Admin, Later, cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.AcknowledgeAllAsync(Pat, IssueKinds.Admin, Later, cancelled.Token));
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
                TargetId = Kim,
                RaisedUtc = raisedUtc,
            },
            CancellationToken.None
        );
    }
}
