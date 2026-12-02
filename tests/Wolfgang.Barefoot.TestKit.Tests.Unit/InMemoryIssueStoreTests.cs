using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Search = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid OtherSearch = Guid.Parse("9da4b5c6-d7e8-4f90-8a1b-2c3d4e5f6071");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task RaiseAsync_when_the_issue_is_new_keeps_it_as_raised_and_open()
    {
        var issue = Issue();

        Assert.True(await _store.RaiseAsync(issue, CancellationToken.None));
        Assert.Same(issue, Assert.Single(_store.Raised));
        Assert.Same(issue, Assert.Single(_store.Open));
    }



    [Fact]
    public async Task RaiseAsync_when_the_same_issue_is_open_raises_no_second_one()
    {
        await _store.RaiseAsync(Issue(), CancellationToken.None);

        Assert.False(await _store.RaiseAsync(Issue() with { Subject = "Again" }, CancellationToken.None));
        Assert.Single(_store.Raised);
    }



    [Fact]
    public async Task RaiseAsync_when_the_person_kind_or_thing_differs_raises_another()
    {
        await _store.RaiseAsync(Issue(), CancellationToken.None);

        Assert.True(await _store.RaiseAsync(Issue() with { UserId = Kim }, CancellationToken.None));
        Assert.True(await _store.RaiseAsync(Issue() with { Kind = IssueKind.ResortOffline }, CancellationToken.None));
        Assert.True(await _store.RaiseAsync(Issue() with { TargetId = OtherSearch }, CancellationToken.None));
        Assert.Equal(4, _store.Open.Count);
    }



    [Fact]
    public async Task ResolveAsync_when_people_have_the_issue_closes_it_for_each_and_keeps_the_others()
    {
        await _store.RaiseAsync(Issue(), CancellationToken.None);
        await _store.RaiseAsync(Issue() with { UserId = Kim }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { TargetId = OtherSearch }, CancellationToken.None);
        await _store.RaiseAsync(Issue() with { Kind = IssueKind.ResortOffline }, CancellationToken.None);

        var resolved = await _store.ResolveAsync(IssueKind.WindowPassed, Search, Now.AddHours(1), CancellationToken.None);

        Assert.Equal(2, resolved);
        Assert.Equal(2, _store.Open.Count);
        Assert.Equal(4, _store.Raised.Count);
        Assert.Contains(_store.Open, open => open.TargetId == OtherSearch);
        Assert.Contains(_store.Open, open => open.Kind == IssueKind.ResortOffline);
    }



    [Fact]
    public async Task RaiseAsync_when_the_earlier_issue_was_resolved_raises_it_again()
    {
        await _store.RaiseAsync(Issue(), CancellationToken.None);
        await _store.ResolveAsync(IssueKind.WindowPassed, Search, Now, CancellationToken.None);

        Assert.True(await _store.RaiseAsync(Issue(), CancellationToken.None));
        Assert.Equal(2, _store.Raised.Count);
    }



    [Fact]
    public async Task RaiseAsync_when_the_issue_is_null_or_a_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("issue", () => _store.RaiseAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.RaiseAsync(Issue(), cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ResolveAsync(IssueKind.WindowPassed, Search, Now, cancelled.Token));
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
