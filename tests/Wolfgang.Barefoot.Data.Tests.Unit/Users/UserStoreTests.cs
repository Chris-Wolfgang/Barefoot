using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Users;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Users;

/// <summary>
/// The user store keeps the people who have signed in (ADR 0004 §8). On SQLite.
/// </summary>
public sealed class UserStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task FindAsync_when_the_person_has_signed_in_gives_them_as_stored()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).FindAsync(Pat, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(Pat, pat.Oid);
        Assert.Equal("Pat Example", pat.DisplayName);
        Assert.Equal("pat@example.com", pat.Email);
        Assert.Equal(UserRole.Editor, pat.Role);
        Assert.Equal(Now, pat.LastSeenUtc);
        Assert.Equal(3, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now.AddDays(-7), pat.DisclaimerAcceptedUtc);
        Assert.Equal("America/New_York", pat.TimeZoneId);
        Assert.Equal(2, pat.DefaultAdultCount);
        Assert.Equal(1, pat.DefaultChildCount);
        Assert.Equal(4, pat.DefaultInfantCount);
        Assert.Equal(Now.AddDays(-1), pat.SessionsValidAfterUtc);
        Assert.Equal(1, pat.Version);
    }



    [Fact]
    public async Task FindAsync_when_the_person_has_searches_counts_their_active_ones_only()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        Assert.Equal(2, (await store.FindAsync(Pat, CancellationToken.None))!.ActiveSearchCount);
        Assert.Equal(0, (await store.FindAsync(Kim, CancellationToken.None))!.ActiveSearchCount);
    }



    [Fact]
    public async Task FindAsync_when_a_person_has_chosen_nothing_gives_the_empty_values()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var kim = await new UserStore(context).FindAsync(Kim, CancellationToken.None);

        Assert.NotNull(kim);
        Assert.Equal(UserRole.Viewer, kim.Role);
        Assert.Null(kim.DisclaimerVersionAccepted);
        Assert.Null(kim.DisclaimerAcceptedUtc);
        Assert.Null(kim.TimeZoneId);
        Assert.Null(kim.SessionsValidAfterUtc);
    }



    [Fact]
    public async Task FindAsync_when_nobody_with_that_id_has_signed_in_gives_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new UserStore(context).FindAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_database_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new UserStore(null!));
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.AddRange
        (
            new AppUser
            {
                Oid = Pat,
                DisplayName = "Pat Example",
                Email = "pat@example.com",
                LastSeenUtc = Now,
                Role = UserRole.Editor,
                DisclaimerVersionAccepted = 3,
                DisclaimerAcceptedUtc = Now.AddDays(-7),
                TimeZoneId = "America/New_York",
                DefaultAdultCount = 2,
                DefaultChildCount = 1,
                DefaultInfantCount = 4,
                SessionsValidAfterUtc = Now.AddDays(-1),
            },
            new AppUser { Oid = Kim, DisplayName = "Kim Example", Email = "kim@example.com", LastSeenUtc = Now }
        );
        seed.SearchMatrices.AddRange
        (
            Search(10, Pat, "Spring", SearchStatus.Active),
            Search(11, Pat, "Summer", SearchStatus.Active),
            Search(12, Pat, "Autumn", SearchStatus.Inactive),
            Search(13, Pat, "Winter", SearchStatus.Draft),
            Search(14, Kim, "Spring", SearchStatus.Draft)
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search
    (
        int id,
        Guid owner,
        string name,
        SearchStatus status
    )
    {
        return new SearchMatrix
        {
            Id = Id(id),
            OwnerId = owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = status,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_person_is_new_stores_them_with_two_adults()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var lee = await new UserStore(context).RecordSignInAsync(new SignIn(Id(3), "Lee Example", "lee@example.com", UserRole.Admin), Now, CancellationToken.None);

        Assert.Equal(Id(3), lee.Oid);
        Assert.Equal("Lee Example", lee.DisplayName);
        Assert.Equal("lee@example.com", lee.Email);
        Assert.Equal(UserRole.Admin, lee.Role);
        Assert.Equal(Now, lee.LastSeenUtc);
        Assert.Equal(2, lee.DefaultAdultCount);
        Assert.Equal(0, lee.DefaultChildCount);
        Assert.Equal(0, lee.DefaultInfantCount);
        Assert.Equal(0, lee.ActiveSearchCount);
        Assert.Equal(1, lee.Version);
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_person_is_known_brings_what_the_directory_says_up_to_date()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            await new UserStore(context).RecordSignInAsync(new SignIn(Pat, "Pat Sample", "pat.sample@example.com", UserRole.Viewer), Now.AddHours(1), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var pat = await new UserStore(check).FindAsync(Pat, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal("Pat Sample", pat.DisplayName);
        Assert.Equal("pat.sample@example.com", pat.Email);
        Assert.Equal(UserRole.Viewer, pat.Role);
        Assert.Equal(Now.AddHours(1), pat.LastSeenUtc);
        Assert.Equal(2, pat.Version);
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_person_is_known_keeps_what_they_chose()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).RecordSignInAsync(new SignIn(Pat, "Pat Example", "pat@example.com", UserRole.Editor), Now, CancellationToken.None);

        Assert.Equal(3, pat.DisclaimerVersionAccepted);
        Assert.Equal("America/New_York", pat.TimeZoneId);
        Assert.Equal(1, pat.DefaultChildCount);
        Assert.Equal(2, pat.ActiveSearchCount);
    }



    [Fact]
    public async Task RecordSignInAsync_when_only_the_instant_differs_leaves_the_version_as_it_was()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).RecordSignInAsync(new SignIn(Pat, "Pat Example", "pat@example.com", UserRole.Editor), Now.AddHours(2), CancellationToken.None);

        Assert.Equal(Now.AddHours(2), pat.LastSeenUtc);
        Assert.Equal(1, pat.Version);
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_sign_in_is_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("signIn", () => store.RecordSignInAsync(null!, Now, CancellationToken.None));
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_person_is_known_stores_the_version_and_the_instant()
    {
        await using var database = await SeededAsync();

        StoredUser? accepted;
        await using (var context = database.NewContext())
        {
            accepted = await new UserStore(context).AcceptTermsAsync(Kim, 4, Now.AddMinutes(5), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var kim = await new UserStore(check).FindAsync(Kim, CancellationToken.None);

        Assert.NotNull(accepted);
        Assert.Equal(4, accepted.DisclaimerVersionAccepted);
        Assert.Equal(Now.AddMinutes(5), accepted.DisclaimerAcceptedUtc);
        Assert.Equal(2, accepted.Version);
        Assert.Equal(accepted, kim);
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_person_accepted_an_older_version_replaces_it()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).AcceptTermsAsync(Pat, 4, Now, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(4, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now, pat.DisclaimerAcceptedUtc);
        Assert.Equal(2, pat.ActiveSearchCount);
    }



    [Fact]
    public async Task AcceptTermsAsync_when_nobody_with_that_id_has_signed_in_stores_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        Assert.Null(await store.AcceptTermsAsync(Id(99), 4, Now, CancellationToken.None));
        Assert.Null(await store.FindAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_is_at_the_version_given_replaces_the_preferences()
    {
        await using var database = await SeededAsync();

        StoredUser? updated;
        await using (var context = database.NewContext())
        {
            updated = await new UserStore(context).UpdateProfileAsync(Pat, 1, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var pat = await new UserStore(check).FindAsync(Pat, CancellationToken.None);

        Assert.NotNull(updated);
        Assert.Equal("Europe/London", updated.TimeZoneId);
        Assert.Equal(3, updated.DefaultAdultCount);
        Assert.Equal(2, updated.DefaultChildCount);
        Assert.Equal(1, updated.DefaultInfantCount);
        Assert.Equal(2, updated.Version);
        Assert.Equal(updated, pat);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_no_zone_is_chosen_clears_the_one_stored()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).UpdateProfileAsync(Pat, 1, new UserProfile(TimeZoneId: null, 2, 0, 0), CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Null(pat.TimeZoneId);
        Assert.Equal("Pat Example", pat.DisplayName);
        Assert.Equal(3, pat.DisclaimerVersionAccepted);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_has_changed_since_or_is_not_known_stores_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        Assert.Null(await store.UpdateProfileAsync(Pat, 7, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None));
        Assert.Null(await store.UpdateProfileAsync(Id(99), 1, new UserProfile("Europe/London", 3, 2, 1), CancellationToken.None));
        Assert.Equal("America/New_York", (await store.FindAsync(Pat, CancellationToken.None))!.TimeZoneId);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_the_preferences_are_missing_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("profile", () => store.UpdateProfileAsync(Pat, 1, null!, CancellationToken.None));
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_version_is_already_accepted_keeps_the_first_instant()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var pat = await new UserStore(context).AcceptTermsAsync(Pat, 3, Now, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(3, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now.AddDays(-7), pat.DisclaimerAcceptedUtc);
        Assert.Equal(1, pat.Version);
    }



    [Fact]
    public async Task EndSessionsAsync_when_the_row_is_at_the_version_given_stores_the_instant()
    {
        await using var database = await SeededAsync();

        StoredUser? ended;
        await using (var context = database.NewContext())
        {
            ended = await new UserStore(context).EndSessionsAsync(Kim, 1, Now.AddMinutes(9), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var kim = await new UserStore(check).FindAsync(Kim, CancellationToken.None);

        Assert.NotNull(ended);
        Assert.Equal(Now.AddMinutes(9), ended.SessionsValidAfterUtc);
        Assert.Equal(2, ended.Version);
        Assert.Equal(ended, kim);
    }



    [Fact]
    public async Task EndSessionsAsync_when_the_row_has_changed_since_or_is_not_known_stores_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new UserStore(context);

        Assert.Null(await store.EndSessionsAsync(Pat, 7, Now, CancellationToken.None));
        Assert.Null(await store.EndSessionsAsync(Id(99), 1, Now, CancellationToken.None));
        Assert.Equal(Now.AddDays(-1), (await store.FindAsync(Pat, CancellationToken.None))!.SessionsValidAfterUtc);
    }
}
