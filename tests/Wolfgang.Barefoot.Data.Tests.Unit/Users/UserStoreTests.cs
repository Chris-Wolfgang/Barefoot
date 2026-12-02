using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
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
}
