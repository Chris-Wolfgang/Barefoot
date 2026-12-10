using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Users;

public sealed class UserAccountsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly SignIn PatSignsIn = new(Pat, "Pat Example", "pat@example.com", UserRole.Editor);

    private readonly InMemoryUserStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly UserAccounts _accounts;



    public UserAccountsTests()
    {
        _accounts = new UserAccounts(_store, _settings, _clock);
    }



    [Fact]
    public async Task SignInAsync_when_the_person_is_new_stores_them_and_gives_their_row()
    {
        var pat = await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);

        Assert.Equal(Pat, pat.Id);
        Assert.Equal("Pat Example", pat.DisplayName);
        Assert.Equal("pat@example.com", pat.Email);
        Assert.Equal(UserRole.Editor, pat.Role);
        Assert.Equal(TestClock.DefaultStart, pat.LastSeenUtc);
        Assert.Equal(0, pat.ActiveSearchCount);
        Assert.Equal(5, pat.ActiveSearchLimit);
        Assert.Null(pat.DisclaimerVersionAccepted);
        Assert.Null(pat.DisclaimerAcceptedUtc);
        Assert.False(pat.CanOwnSearch);
        Assert.Null(pat.TimeZoneId);
        Assert.Equal(2, pat.DefaultAdultCount);
        Assert.Equal(0, pat.DefaultChildCount);
        Assert.Equal(0, pat.DefaultInfantCount);
        Assert.Null(pat.SessionsValidAfterUtc);
        Assert.Equal(1, pat.Version);
    }



    [Fact]
    public async Task SignInAsync_when_the_person_signs_in_again_brings_them_up_to_date_at_the_instant_of_the_clock()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);
        _clock.Advance(TimeSpan.FromHours(3));

        var pat = await _accounts.SignInAsync(PatSignsIn with { Role = UserRole.Admin }, CancellationToken.None);

        Assert.Equal(UserRole.Admin, pat.Role);
        Assert.Equal(TestClock.DefaultStart.AddHours(3), pat.LastSeenUtc);
        Assert.Equal(pat, await _accounts.GetAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task GetAsync_when_the_person_is_stored_gives_everything_the_store_holds()
    {
        var accepted = TestClock.DefaultStart.AddDays(-2);
        var signedOut = TestClock.DefaultStart.AddDays(-1);
        _store.Put
        (
            new StoredUser
            {
                Oid = Kim,
                DisplayName = "Kim Example",
                Email = "kim@example.com",
                Role = UserRole.Viewer,
                LastSeenUtc = TestClock.DefaultStart,
                DisclaimerVersionAccepted = Terms.CurrentVersion,
                DisclaimerAcceptedUtc = accepted,
                TimeZoneId = "Europe/London",
                DefaultAdultCount = 3,
                DefaultChildCount = 2,
                DefaultInfantCount = 1,
                SessionsValidAfterUtc = signedOut,
                Version = 7,
                ActiveSearchCount = 4,
            }
        );
        _settings.Set(RunSettings.MaxActiveSearchesPerUser, 9);

        var kim = await _accounts.GetAsync(Kim, CancellationToken.None);

        Assert.Equal
        (
            new UserResponse
            (
                Kim,
                "Kim Example",
                "kim@example.com",
                UserRole.Viewer,
                ActiveSearchCount: 4,
                ActiveSearchLimit: 9,
                TestClock.DefaultStart,
                Terms.CurrentVersion,
                accepted,
                CanOwnSearch: true,
                "Europe/London",
                DefaultAdultCount: 3,
                DefaultChildCount: 2,
                DefaultInfantCount: 1,
                signedOut,
                Version: 7
            ),
            kim
        );
    }



    [Fact]
    public async Task GetAsync_when_the_person_accepted_an_older_version_of_the_terms_says_they_cannot_own_a_search()
    {
        var pat = await _store.RecordSignInAsync(PatSignsIn, TestClock.DefaultStart, CancellationToken.None);
        _store.Put(pat with { DisclaimerVersionAccepted = Terms.CurrentVersion - 1 });

        Assert.False((await _accounts.GetAsync(Pat, CancellationToken.None)).CanOwnSearch);
    }



    [Fact]
    public async Task GetAsync_when_nobody_with_that_id_has_signed_in_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.GetAsync(Kim, CancellationToken.None));

        Assert.Same(UserErrors.NotFound, thrown.Code);
        Assert.Equal("There is no person 40000000-0000-4000-8000-000000000003.", thrown.Message);
    }



    [Fact]
    public async Task Calls_when_something_is_missing_throw()
    {
        Assert.Throws<ArgumentNullException>("store", () => new UserAccounts(null!, _settings, _clock));
        Assert.Throws<ArgumentNullException>("settings", () => new UserAccounts(_store, null!, _clock));
        Assert.Throws<ArgumentNullException>("clock", () => new UserAccounts(_store, _settings, null!));
        await Assert.ThrowsAsync<ArgumentNullException>("signIn", () => _accounts.SignInAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_the_version_is_the_one_in_force_records_it_at_the_instant_of_the_clock()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(2));

        var pat = await _accounts.AcceptDisclaimerAsync(Pat, new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None);

        Assert.Equal(Terms.CurrentVersion, pat.DisclaimerVersionAccepted);
        Assert.Equal(TestClock.DefaultStart.AddMinutes(2), pat.DisclaimerAcceptedUtc);
        Assert.True(pat.CanOwnSearch);
        Assert.Equal(2, pat.Version);
        Assert.Equal(pat, await _accounts.GetAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_the_version_is_already_accepted_changes_nothing()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);
        var first = await _accounts.AcceptDisclaimerAsync(Pat, new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None);
        _clock.Advance(TimeSpan.FromDays(1));

        var again = await _accounts.AcceptDisclaimerAsync(Pat, new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None);

        Assert.Equal(first, again);
    }



    [Theory]
    [InlineData(Terms.CurrentVersion - 1)]
    [InlineData(Terms.CurrentVersion + 1)]
    public async Task AcceptDisclaimerAsync_when_the_version_is_not_the_one_in_force_is_refused_and_records_nothing(int version)
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.AcceptDisclaimerAsync(Pat, new AcceptDisclaimerRequest(version), CancellationToken.None));

        Assert.Same(UserErrors.TermsVersionNotCurrent, thrown.Code);
        Assert.Null((await _accounts.GetAsync(Pat, CancellationToken.None)).DisclaimerVersionAccepted);
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_nobody_with_that_id_has_signed_in_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.AcceptDisclaimerAsync(Kim, new AcceptDisclaimerRequest(Terms.CurrentVersion), CancellationToken.None));

        Assert.Same(UserErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task AcceptDisclaimerAsync_when_the_request_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => _accounts.AcceptDisclaimerAsync(Pat, null!, CancellationToken.None));
    }



    [Fact]
    public async Task ListAsync_when_people_have_signed_in_gives_them_in_name_order_with_the_limit_of_the_settings()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);
        await _accounts.SignInAsync(new SignIn(Kim, "Kim Example", "kim@example.com", UserRole.Viewer), CancellationToken.None);

        var page = await _accounts.ListAsync(new UserFilter(), new PageRequest(Size: 1), CancellationToken.None);

        var kim = Assert.Single(page.Items);
        Assert.Equal(Kim, kim.Id);
        Assert.Equal(5, kim.ActiveSearchLimit);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(0, page.FirstItemIndex);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
        Assert.Equal([Pat], (await _accounts.ListAsync(new UserFilter(), new PageRequest(page.NextCursor, Size: 1), CancellationToken.None)).Items.Select(user => user.Id));
    }



    [Theory]
    [InlineData("name:sideways", 10)]
    [InlineData(null, 0)]
    public async Task ListAsync_when_the_page_is_not_valid_is_refused(string? sort, int size)
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.ListAsync(new UserFilter(), new PageRequest(Sort: sort, Size: size), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, thrown.Code);
    }



    [Fact]
    public async Task ListAsync_when_the_filter_is_missing_throws_before_the_page_is_read()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _accounts.ListAsync(null!, new PageRequest(Size: 0), CancellationToken.None));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_is_at_the_version_read_replaces_the_preferences()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);

        var pat = await _accounts.UpdateProfileAsync(Pat, 1, new UpdateProfileRequest(" America/New_York ", 3, 1, 2), CancellationToken.None);

        Assert.Equal("America/New_York", pat.TimeZoneId);
        Assert.Equal(3, pat.DefaultAdultCount);
        Assert.Equal(1, pat.DefaultChildCount);
        Assert.Equal(2, pat.DefaultInfantCount);
        Assert.Equal(2, pat.Version);
        Assert.Equal(5, pat.ActiveSearchLimit);
        Assert.Equal(pat, await _accounts.GetAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_changed_since_it_was_read_is_refused_and_changes_nothing()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.UpdateProfileAsync(Pat, 2, new UpdateProfileRequest(null, 3), CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Equal(2, (await _accounts.GetAsync(Pat, CancellationToken.None)).DefaultAdultCount);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_nobody_with_that_id_has_signed_in_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.UpdateProfileAsync(Kim, 1, new UpdateProfileRequest(null, 3), CancellationToken.None));

        Assert.Same(UserErrors.NotFound, thrown.Code);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_preferences_break_a_rule_is_refused_before_the_row_is_read()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.UpdateProfileAsync(Kim, 1, new UpdateProfileRequest(null, 0), CancellationToken.None));

        Assert.Same(UserErrors.AdultsNotPositive, thrown.Code);
    }



    [Fact]
    public async Task SignOutEverywhereAsync_when_the_row_is_at_the_version_read_ends_the_sessions_at_the_instant_of_the_clock()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);
        _clock.Advance(TimeSpan.FromMinutes(7));

        var pat = await _accounts.SignOutEverywhereAsync(Pat, 1, CancellationToken.None);

        Assert.Equal(TestClock.DefaultStart.AddMinutes(7), pat.SessionsValidAfterUtc);
        Assert.Equal(2, pat.Version);
        Assert.Equal(pat, await _accounts.GetAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task SignOutEverywhereAsync_when_the_row_changed_since_it_was_read_is_refused_and_changes_nothing()
    {
        await _accounts.SignInAsync(PatSignsIn, CancellationToken.None);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.SignOutEverywhereAsync(Pat, 7, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, thrown.Code);
        Assert.Null((await _accounts.GetAsync(Pat, CancellationToken.None)).SessionsValidAfterUtc);
    }



    [Fact]
    public async Task SignOutEverywhereAsync_when_nobody_with_that_id_has_signed_in_is_not_found()
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => _accounts.SignOutEverywhereAsync(Kim, 1, CancellationToken.None));

        Assert.Same(UserErrors.NotFound, thrown.Code);
    }
}
