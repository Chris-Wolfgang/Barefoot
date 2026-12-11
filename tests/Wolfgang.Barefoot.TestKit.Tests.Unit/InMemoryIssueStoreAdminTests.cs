using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Issues;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryIssueStoreAdminTests
{
    private static readonly Guid Alex = Guid.Parse("79000000-0000-4000-8000-000000000001");

    private static readonly Guid Robin = Guid.Parse("79000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 7, 15, 0, TimeSpan.Zero);

    private readonly InMemoryIssueStore _store = new();



    [Fact]
    public async Task RaiseForAdminsAsync_when_no_Admin_is_held_raises_nothing()
    {
        Assert.Equal(0, await _store.RaiseForAdminsAsync(Issue(), CancellationToken.None));
        Assert.Empty(_store.OpenForAdmins);
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_Admins_are_held_raises_once_per_Admin_apart_from_the_other_lists_and_resolves_with_them()
    {
        _store.HoldAdmins(Alex, Robin);

        var first = await _store.RaiseForAdminsAsync(Issue(), CancellationToken.None);
        var again = await _store.RaiseForAdminsAsync(Issue(), CancellationToken.None);

        Assert.Equal((2, 0), (first, again));
        Assert.Equal([Alex, Robin], _store.OpenForAdmins.Select(issue => issue.UserId));
        Assert.Empty(_store.Open);
        Assert.Empty(_store.Raised);
        Assert.Equal(2, await _store.ResolveAsync(IssueKind.AllDeliveriesFailed, null, Now, CancellationToken.None));
        Assert.Empty(_store.OpenForAdmins);
    }



    [Fact]
    public async Task RaiseForAdminsAsync_when_given_nothing_or_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentNullException>("issue", () => _store.RaiseForAdminsAsync(null!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.RaiseForAdminsAsync(Issue(), cancelled.Token));
    }



    private static NewIssue Issue()
    {
        return new NewIssue
        {
            UserId = Guid.Empty,
            Kind = IssueKind.AllDeliveriesFailed,
            Subject = "Every digest of the last send failed.",
            ResolvesWhen = "A digest is delivered.",
            RaisedUtc = Now,
        };
    }
}
