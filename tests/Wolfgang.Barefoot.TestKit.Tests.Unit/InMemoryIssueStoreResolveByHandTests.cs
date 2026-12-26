using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreResolveByHandTests
{
    private static readonly Guid Ada = Guid.Parse("b1c2d3e4-f5a6-4b7c-8d9e-0f1a2b3c4d5e");

    private static readonly Guid Bea = Guid.Parse("c2d3e4f5-a6b7-4c8d-9e0f-1a2b3c4d5e6f");

    private static readonly Guid Run = Guid.Parse("d3e4f5a6-b7c8-4d9e-8f1a-2b3c4d5e6f70");

    private static readonly Guid OtherRun = Guid.Parse("e4f5a6b7-c8d9-4e0f-9a2b-3c4d5e6f7081");

    private static readonly DateTimeOffset Now = new(2026, 12, 20, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task ResolveByHandAsync_when_every_Admin_has_the_issue_closes_it_for_each_and_records_the_call()
    {
        _store.HoldAdmins(Ada, Bea);
        await _store.RaiseForAdminsAsync(NegativeFareIssue.Of(Run, "LS", 900m, 1000m, 1, Now), CancellationToken.None);
        await _store.RaiseForAdminsAsync(NegativeFareIssue.Of(OtherRun, "LS", 900m, 1000m, 1, Now), CancellationToken.None);

        var resolved = await _store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Ada, "Checked.", Now, CancellationToken.None);

        Assert.Equal(2, resolved);
        Assert.Equal([OtherRun, OtherRun], _store.OpenForAdmins.Select(issue => issue.TargetId));
        Assert.Equal
        (
            [new InMemoryIssueStore.HandResolve(IssueKind.NegativeFareStored, Run, Ada, "Checked.", Now, 2)],
            _store.ResolvedByHand
        );
    }



    [Fact]
    public async Task ResolveByHandAsync_when_nothing_is_open_records_the_call_with_no_issue_taken()
    {
        var resolved = await _store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Bea, null, Now, CancellationToken.None);

        Assert.Equal(0, resolved);
        Assert.Equal(0, Assert.Single(_store.ResolvedByHand).Count);
    }



    [Fact]
    public async Task ResolvedByHand_when_read_gives_what_was_resolved_by_whom_and_when()
    {
        await _store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Bea, null, Now, CancellationToken.None);

        var call = Assert.Single(_store.ResolvedByHand);

        Assert.Equal(IssueKind.NegativeFareStored, call.Kind);
        Assert.Equal(Run, call.TargetId);
        Assert.Equal(Bea, call.ResolvedByUserId);
        Assert.Equal(Now, call.ResolvedUtc);
    }



    [Fact]
    public async Task ResolveByHandAsync_when_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ResolveByHandAsync(IssueKind.NegativeFareStored, Run, Ada, null, Now, cancelled.Token));
    }
}
