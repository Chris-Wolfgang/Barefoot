using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryUserStoreTests
{
    private static readonly Guid Pat = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5");

    private static readonly Guid Kim = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);

    private static readonly SignIn PatSignsIn = new(Pat, "Pat Example", "pat@example.com", UserRole.Editor);

    private readonly InMemoryUserStore _store = new();



    [Fact]
    public async Task RecordSignInAsync_when_the_person_is_new_keeps_them_with_two_adults()
    {
        var pat = await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        Assert.Equal(Pat, pat.Oid);
        Assert.Equal("Pat Example", pat.DisplayName);
        Assert.Equal("pat@example.com", pat.Email);
        Assert.Equal(UserRole.Editor, pat.Role);
        Assert.Equal(Now, pat.LastSeenUtc);
        Assert.Equal(2, pat.DefaultAdultCount);
        Assert.Equal(0, pat.DefaultChildCount);
        Assert.Equal(0, pat.DefaultInfantCount);
        Assert.Equal(0, pat.ActiveSearchCount);
        Assert.Equal(1, pat.Version);
        Assert.Equal(pat, await _store.FindAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_directory_says_something_new_raises_the_version()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        var pat = await _store.RecordSignInAsync(PatSignsIn with { DisplayName = "Pat Sample", Role = UserRole.Admin }, Now.AddHours(1), CancellationToken.None);

        Assert.Equal("Pat Sample", pat.DisplayName);
        Assert.Equal(UserRole.Admin, pat.Role);
        Assert.Equal(Now.AddHours(1), pat.LastSeenUtc);
        Assert.Equal(2, pat.Version);
    }



    [Fact]
    public async Task RecordSignInAsync_when_only_the_instant_differs_leaves_the_version_as_it_was()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        var pat = await _store.RecordSignInAsync(PatSignsIn, Now.AddHours(1), CancellationToken.None);

        Assert.Equal(Now.AddHours(1), pat.LastSeenUtc);
        Assert.Equal(1, pat.Version);
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_person_is_known_keeps_the_version_and_the_instant()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        var pat = await _store.AcceptTermsAsync(Pat, 3, Now.AddMinutes(1), CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(3, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now.AddMinutes(1), pat.DisclaimerAcceptedUtc);
        Assert.Equal(2, pat.Version);
        Assert.Equal(pat, await _store.FindAsync(Pat, CancellationToken.None));
        Assert.Null(await _store.AcceptTermsAsync(Kim, 3, Now, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_is_at_the_version_given_replaces_the_preferences()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        var pat = await _store.UpdateProfileAsync(Pat, 1, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal("Europe/London", pat.TimeZoneId);
        Assert.Equal(3, pat.DefaultAdultCount);
        Assert.Equal(2, pat.DefaultChildCount);
        Assert.Equal(1, pat.DefaultInfantCount);
        Assert.Equal(2, pat.Version);
        Assert.Equal(pat, await _store.FindAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_has_changed_since_or_is_not_known_keeps_nothing()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        Assert.Null(await _store.UpdateProfileAsync(Pat, 2, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None));
        Assert.Null(await _store.UpdateProfileAsync(Kim, 1, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None));
        Assert.Null((await _store.FindAsync(Pat, CancellationToken.None))!.TimeZoneId);
    }



    [Fact]
    public async Task Put_when_a_person_is_given_keeps_them_as_given()
    {
        var pat = await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        _store.Put(pat with { ActiveSearchCount = 4, SessionsValidAfterUtc = Now });

        var found = await _store.FindAsync(Pat, CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal(4, found.ActiveSearchCount);
        Assert.Equal(Now, found.SessionsValidAfterUtc);
        Assert.Null(await _store.FindAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task Calls_when_something_is_missing_throw()
    {
        Assert.Throws<ArgumentNullException>("user", () => _store.Put(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("signIn", () => _store.RecordSignInAsync(null!, Now, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("profile", () => _store.UpdateProfileAsync(Pat, 1, null!, CancellationToken.None));
    }



    [Fact]
    public async Task Calls_when_cancelled_throw()
    {
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.FindAsync(Pat, cancelled));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.RecordSignInAsync(PatSignsIn, Now, cancelled));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.AcceptTermsAsync(Pat, 1, Now, cancelled));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.UpdateProfileAsync(Pat, 1, new UserProfile(TimeZoneId: null, 2, 0, 0), cancelled));
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_version_is_already_accepted_keeps_the_first_instant()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);
        var first = await _store.AcceptTermsAsync(Pat, 3, Now.AddMinutes(1), CancellationToken.None);

        var again = await _store.AcceptTermsAsync(Pat, 3, Now.AddDays(1), CancellationToken.None);

        Assert.Equal(first, again);
        Assert.Equal(first, await _store.FindAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task EndSessionsAsync_when_the_row_is_at_the_version_given_keeps_the_instant()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        var pat = await _store.EndSessionsAsync(Pat, 1, Now.AddMinutes(9), CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(Now.AddMinutes(9), pat.SessionsValidAfterUtc);
        Assert.Equal(2, pat.Version);
        Assert.Equal(pat, await _store.FindAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task EndSessionsAsync_when_the_row_has_changed_since_or_is_not_known_or_the_call_is_cancelled_keeps_nothing()
    {
        await _store.RecordSignInAsync(PatSignsIn, Now, CancellationToken.None);

        Assert.Null(await _store.EndSessionsAsync(Pat, 2, Now, CancellationToken.None));
        Assert.Null(await _store.EndSessionsAsync(Kim, 1, Now, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.EndSessionsAsync(Pat, 1, Now, new CancellationToken(canceled: true)));
        Assert.Null((await _store.FindAsync(Pat, CancellationToken.None))!.SessionsValidAfterUtc);
    }



    [Fact]
    public async Task ListAsync_when_followed_by_its_cursors_walks_the_people_by_name_then_id_and_back()
    {
        var firstSam = Guid.Parse("00000000-0000-4000-8000-000000000001");
        var secondSam = Guid.Parse("00000000-0000-4000-8000-000000000002");
        _store.Put(Stored(secondSam, "Sam Example"));
        _store.Put(Stored(Pat, "Pat Example"));
        _store.Put(Stored(firstSam, "Sam Example"));
        _store.Put(Stored(Guid.Empty, "Unassigned"));

        var first = await _store.ListAsync(new UserFilter(), Query(size: 2), CancellationToken.None);
        var second = await _store.ListAsync(new UserFilter(), Query(size: 2, after: first.NextCursor), CancellationToken.None);
        var back = await _store.ListAsync(new UserFilter(), Query(size: 1, before: second.PreviousCursor), CancellationToken.None);
        var descending = await _store.ListAsync(new UserFilter(), Query(size: 3, sort: "-name"), CancellationToken.None);

        Assert.Equal([Pat, firstSam], first.Items.Select(user => user.Oid));
        Assert.Equal(3, first.TotalCount);
        Assert.Equal([secondSam], second.Items.Select(user => user.Oid));
        Assert.Equal([firstSam], back.Items.Select(user => user.Oid));
        Assert.Equal([secondSam, firstSam, Pat], descending.Items.Select(user => user.Oid));
    }



    [Fact]
    public async Task ListAsync_when_the_filter_narrows_the_list_gives_the_people_it_names()
    {
        _store.Put(Stored(Pat, "Pat Example") with { DisclaimerVersionAccepted = Terms.CurrentVersion });
        _store.Put(Stored(Kim, "Kim Example"));

        var found = await _store.ListAsync(new UserFilter(" KIM@example "), Query(size: 5), CancellationToken.None);
        var named = await _store.ListAsync(new UserFilter("pat ex"), Query(size: 5), CancellationToken.None);
        var owners = await _store.ListAsync(new UserFilter(CanOwnSearchOnly: true), Query(size: 5), CancellationToken.None);

        Assert.Equal([Kim], found.Items.Select(user => user.Oid));
        Assert.Equal([Pat], named.Items.Select(user => user.Oid));
        Assert.Equal([Pat], owners.Items.Select(user => user.Oid));
    }



    [Fact]
    public async Task ListAsync_when_an_argument_is_missing_or_the_call_is_cancelled_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _store.ListAsync(null!, Query(size: 1), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListAsync(new UserFilter(), null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListAsync(new UserFilter(), Query(size: 1), new CancellationToken(canceled: true)));
    }



    private static PageQuery Query
    (
        int size,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        Assert.True(PageQuery.TryResolve(new PageRequest(after, before, sort, size), UserLists.Fields, UserLists.ByName, out var query));

        return query;
    }



    private static StoredUser Stored(Guid oid, string name)
    {
        return new StoredUser
        {
            Oid = oid,
            DisplayName = name,
            Email = name.Split(' ')[0].ToLowerInvariant() + "@example.com",
            Role = UserRole.Viewer,
            LastSeenUtc = Now,
            DefaultAdultCount = 2,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
