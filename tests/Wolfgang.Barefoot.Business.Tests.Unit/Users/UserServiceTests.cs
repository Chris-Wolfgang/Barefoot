using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Users;

public sealed class UserServiceTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private readonly InMemoryUserStore _store = new();

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor], DisplayName = "Pat Example", Email = "pat@example.com" };

    private readonly UserAccounts _accounts;

    private readonly UserService _service;



    public UserServiceTests()
    {
        _accounts = new UserAccounts(_store, new InMemorySettings(), _clock);
        _service = new UserService(_accounts, _caller, _caller);
    }



    [Theory]
    [InlineData(new[] { AppRoles.Viewer }, UserRole.Viewer)]
    [InlineData(new[] { AppRoles.Viewer, AppRoles.Editor }, UserRole.Editor)]
    [InlineData(new[] { AppRoles.Editor, AppRoles.Admin, AppRoles.Viewer }, UserRole.Admin)]
    [InlineData(new[] { AppRoles.Scraper, AppRoles.Viewer }, UserRole.Viewer)]
    public async Task SignInAsync_when_the_caller_holds_person_roles_records_the_highest_with_their_name_and_address
    (
        string[] roles,
        UserRole expected
    )
    {
        _caller.Roles = roles;

        var pat = await _service.SignInAsync(CancellationToken.None);

        Assert.Equal(Pat, pat.Id);
        Assert.Equal("Pat Example", pat.DisplayName);
        Assert.Equal("pat@example.com", pat.Email);
        Assert.Equal(expected, pat.Role);
        Assert.Equal(TestClock.DefaultStart, pat.LastSeenUtc);
    }



    [Fact]
    public async Task SignInAsync_when_the_sign_in_carries_no_name_takes_the_address_and_failing_that_the_id()
    {
        _caller.DisplayName = " ";

        Assert.Equal("pat@example.com", (await _service.SignInAsync(CancellationToken.None)).DisplayName);

        _caller.DisplayName = null;
        _caller.Email = null;

        var pat = await _service.SignInAsync(CancellationToken.None);

        Assert.Equal(Pat.ToString(), pat.DisplayName);
        Assert.Equal(string.Empty, pat.Email);
    }



    [Fact]
    public async Task SignInAsync_when_the_caller_holds_no_person_role_is_forbidden_and_records_nothing()
    {
        _caller.Roles = [AppRoles.Scraper];

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.SignInAsync(CancellationToken.None));

        Assert.Same(GeneralErrors.Forbidden, thrown.Code);
        Assert.Null(await _store.FindAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task CallerCalls_when_nobody_is_signed_in_are_refused()
    {
        _caller.PersonId = null;

        Assert.Same(GeneralErrors.NotSignedIn, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.SignInAsync(CancellationToken.None))).Code);
        Assert.Same(GeneralErrors.NotSignedIn, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetCurrentAsync(CancellationToken.None))).Code);
        Assert.Same(GeneralErrors.NotSignedIn, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.AcceptDisclaimerAsync(new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None))).Code);
        Assert.Same(GeneralErrors.NotSignedIn, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.UpdateProfileAsync(1, new UpdateProfileRequest(null, 2), CancellationToken.None))).Code);
    }



    [Fact]
    public async Task CallerCalls_when_they_have_signed_in_read_and_change_their_own_row()
    {
        await _service.SignInAsync(CancellationToken.None);

        var current = await _service.GetCurrentAsync(CancellationToken.None);
        var accepted = await _service.AcceptDisclaimerAsync(new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None);
        var updated = await _service.UpdateProfileAsync(accepted.Version, new UpdateProfileRequest("Europe/London", 1), CancellationToken.None);

        Assert.Equal(Pat, current.Id);
        Assert.True(accepted.CanOwnSearch);
        Assert.Equal("Europe/London", updated.TimeZoneId);
        Assert.Equal(1, updated.DefaultAdultCount);
    }



    [Fact]
    public async Task GetCurrentAsync_when_the_caller_has_not_signed_in_yet_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetCurrentAsync(CancellationToken.None));

        Assert.Same(UserErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task ManagerCalls_when_the_caller_is_an_Admin_read_the_list_and_another_person_and_sign_them_out()
    {
        await _accounts.SignInAsync(new SignIn(Kim, "Kim Example", "kim@example.com", UserRole.Viewer), CancellationToken.None);
        _caller.Roles = [AppRoles.Admin];

        var page = await _service.ListAsync(new UserFilter(), new PageRequest(), CancellationToken.None);
        var kim = await _service.GetAsync(Kim, CancellationToken.None);
        var signedOut = await _service.SignOutEverywhereAsync(Kim, kim.Version, CancellationToken.None);

        Assert.Equal([Kim], page.Items.Select(user => user.Id));
        Assert.Equal("Kim Example", kim.DisplayName);
        Assert.Equal(TestClock.DefaultStart, signedOut.SessionsValidAfterUtc);
    }



    [Fact]
    public async Task ManagerCalls_when_the_caller_may_not_manage_users_are_forbidden()
    {
        await _accounts.SignInAsync(new SignIn(Kim, "Kim Example", "kim@example.com", UserRole.Viewer), CancellationToken.None);

        Assert.Same(GeneralErrors.Forbidden, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListAsync(new UserFilter(), new PageRequest(), CancellationToken.None))).Code);
        Assert.Same(GeneralErrors.Forbidden, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(Kim, CancellationToken.None))).Code);
        Assert.Same(GeneralErrors.Forbidden, (await Assert.ThrowsAsync<ErrorCodeException>(() => _service.SignOutEverywhereAsync(Kim, 1, CancellationToken.None))).Code);
        Assert.Null((await _accounts.GetAsync(Kim, CancellationToken.None)).SessionsValidAfterUtc);
    }



    [Fact]
    public void Constructor_when_something_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("accounts", () => new UserService(null!, _caller, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new UserService(_accounts, null!, _caller));
        Assert.Throws<ArgumentNullException>("identity", () => new UserService(_accounts, _caller, null!));
    }
}
