using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreResolveEachTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Search = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid OtherSearch = Guid.Parse("9da4b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");

    private static readonly Guid ThirdSearch = Guid.Parse("aeb5c6d7-e8f9-4a01-9b2c-3d4e5f607182");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task ResolveEachAsync_when_people_have_issues_about_the_things_closes_only_those()
    {
        await _store.RaiseAsync(Issue(), CancellationToken.None);
        await _store.RaiseAsync(Issue() with { UserId = Kim }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { TargetId = OtherSearch }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { TargetId = ThirdSearch }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { Kind = IssueKind.ResortOffline }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { TargetId = null }, CancellationToken.None);

        var resolved = await _store.ResolveEachAsync(IssueKind.WindowPassed, [Search, OtherSearch], Now, CancellationToken.None);

        Assert.Equal(3, resolved);
        Assert.Equal(3, _store.Open.Count);
        Assert.Contains(_store.Open, open => open.TargetId == ThirdSearch);
        Assert.Contains(_store.Open, open => open.Kind == IssueKind.ResortOffline);
        Assert.Contains(_store.Open, open => open.TargetId is null);
    }



    [Fact]
    public async Task ResolveCallCount_when_issues_are_resolved_counts_each_call_once()
    {
        await _store.ResolveAsync(IssueKind.WindowPassed, Search, Now, CancellationToken.None);
        await _store.ResolveEachAsync(IssueKind.WindowPassed, [Search, OtherSearch], Now, CancellationToken.None);
        await _store.ResolveEachAsync(IssueKind.ResortOffline, [], Now, CancellationToken.None);

        Assert.Equal(3, _store.ResolveCallCount);
    }



    [Fact]
    public async Task ResolveEachAsync_when_the_things_are_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "targetIds",
            () => _store.ResolveEachAsync(IssueKind.WindowPassed, null!, Now, CancellationToken.None)
        );
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.ResolveEachAsync(IssueKind.WindowPassed, [Search], Now, cancelled.Token)
        );
        Assert.Equal(0, _store.ResolveCallCount);
    }



    private static NewIssue Issue()
    {
        return new NewIssue
        {
            UserId = Pat,
            Kind = IssueKind.WindowPassed,
            Subject = "The check-in window has passed.",
            ResolvesWhen = "Set a new check-in window.",
            TargetId = Search,
            RaisedUtc = Now,
        };
    }
}
