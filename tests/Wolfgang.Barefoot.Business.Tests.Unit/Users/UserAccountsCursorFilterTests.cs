using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Users;

/// <summary>
/// A cursor of the list of people belongs to the filter it was issued under (Barefoot#133).
/// </summary>
public sealed class UserAccountsCursorFilterTests
{
    private readonly UserAccounts _accounts = new(new InMemoryUserStore(), new InMemorySettings(), TestClock.Create());



    public static TheoryData<UserFilter> OtherFilters => new()
    {
        new UserFilter(),
        new UserFilter(Find: "Kim"),
        new UserFilter(Find: "Example", CanOwnSearchOnly: true),
    };



    [Fact]
    public async Task ListAsync_when_the_cursor_has_the_same_filter_accepts_it()
    {
        await SignInAsync();
        var filter = new UserFilter(Find: "Example");

        var first = await _accounts.ListAsync(filter, new PageRequest(Size: 1), CancellationToken.None);
        var second = await _accounts.ListAsync(filter, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
        Assert.Equal(2, second.TotalCount);
    }



    [Theory]
    [MemberData(nameof(OtherFilters))]
    public async Task ListAsync_when_the_cursor_has_another_filter_refuses_it(UserFilter other)
    {
        await SignInAsync();
        var first = await _accounts.ListAsync(new UserFilter(Find: "Example"), new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _accounts.ListAsync(other, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    private async Task SignInAsync()
    {
        await _accounts.SignInAsync(new SignIn(Guid.Parse("40000000-0000-4000-8000-000000000002"), "Pat Example", "pat@example.com", UserRole.Editor), CancellationToken.None);
        await _accounts.SignInAsync(new SignIn(Guid.Parse("40000000-0000-4000-8000-000000000003"), "Kim Example", "kim@example.com", UserRole.Viewer), CancellationToken.None);
    }
}
