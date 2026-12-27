using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Users;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Users;

/// <summary>
/// A write of the user store that another request of the same person overtakes, between its read
/// and its save, is answered as the store documents and not as a failed save (Barefoot#906). On SQLite.
/// </summary>
public sealed class UserStoreRaceTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Lee = Id(3);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly UserProfile Edited = new("Europe/London", 3, 0, 0);



    [Fact]
    public async Task UpdateProfileAsync_when_the_row_changes_between_read_and_save_answers_null()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(AcceptsTermsAsync);

        var pat = await new UserStore(overtaken).UpdateProfileAsync(Pat, 1, Edited, CancellationToken.None);

        await using var check = database.NewContext();
        var stored = await check.AppUsers.SingleAsync(user => user.Oid == Pat);
        Assert.Null(pat);
        Assert.Equal(2, stored.DefaultAdultCount);
        Assert.Equal(4, stored.DisclaimerVersionAccepted);
    }



    [Fact]
    public async Task UpdateProfileAsync_when_tried_again_at_the_changed_version_after_a_lost_race_stores_the_profile()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(AcceptsTermsAsync);
        var store = new UserStore(overtaken);

        await store.UpdateProfileAsync(Pat, 1, Edited, CancellationToken.None);
        var pat = await store.UpdateProfileAsync(Pat, 2, Edited, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(3, pat.DefaultAdultCount);
        Assert.Equal(4, pat.DisclaimerVersionAccepted);
        Assert.Equal(3, pat.Version);
    }



    [Fact]
    public async Task EndSessionsAsync_when_the_row_changes_between_read_and_save_answers_null()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(AcceptsTermsAsync);

        var pat = await new UserStore(overtaken).EndSessionsAsync(Pat, 1, Now, CancellationToken.None);

        await using var check = database.NewContext();
        var stored = await check.AppUsers.SingleAsync(user => user.Oid == Pat);
        Assert.Null(pat);
        Assert.Equal(Now.AddDays(-1), stored.SessionsValidAfterUtc);
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_row_changes_between_read_and_save_accepts_on_the_changed_row()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(EditsProfileAsync);

        var pat = await new UserStore(overtaken).AcceptTermsAsync(Pat, 4, Now, CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(4, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now, pat.DisclaimerAcceptedUtc);
        Assert.Equal(3, pat.DefaultAdultCount);
        Assert.Equal(3, pat.Version);
        Assert.Equal(2, pat.ActiveSearchCount);
    }



    [Fact]
    public async Task AcceptTermsAsync_when_the_same_version_is_accepted_meanwhile_keeps_the_first_instant()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(AcceptsTermsAsync);

        var pat = await new UserStore(overtaken).AcceptTermsAsync(Pat, 4, Now.AddHours(1), CancellationToken.None);

        Assert.NotNull(pat);
        Assert.Equal(4, pat.DisclaimerVersionAccepted);
        Assert.Equal(Now, pat.DisclaimerAcceptedUtc);
        Assert.Equal(2, pat.Version);
    }



    [Fact]
    public async Task RecordSignInAsync_when_the_row_changes_between_read_and_save_records_the_sign_in()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken(EditsProfileAsync);

        var pat = await new UserStore(overtaken).RecordSignInAsync(new SignIn(Pat, "Pat Example", "pat@example.com", UserRole.Editor), Now.AddHours(1), CancellationToken.None);

        Assert.Equal(Now.AddHours(1), pat.LastSeenUtc);
        Assert.Equal(3, pat.DefaultAdultCount);
        Assert.Equal(2, pat.Version);
        Assert.Equal(2, pat.ActiveSearchCount);
    }



    [Fact]
    public async Task RecordSignInAsync_when_another_first_sign_in_lands_meanwhile_records_the_sign_in()
    {
        await using var database = await SeededAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new UserStore(other).RecordSignInAsync(new SignIn(Lee, "Lee Example", "lee@example.com", UserRole.Viewer), Now, CancellationToken.None);
            }
        );

        var lee = await new UserStore(overtaken).RecordSignInAsync(new SignIn(Lee, "Lee Example", "lee@example.com", UserRole.Viewer), Now.AddMinutes(1), CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(Lee, lee.Oid);
        Assert.Equal(Now.AddMinutes(1), lee.LastSeenUtc);
        Assert.Equal(1, await check.AppUsers.CountAsync(user => user.Oid == Lee));
    }



    private static async Task AcceptsTermsAsync(TestDatabase meanwhile)
    {
        await using var other = meanwhile.NewContext();
        await new UserStore(other).AcceptTermsAsync(Pat, 4, Now, CancellationToken.None);
    }



    private static async Task EditsProfileAsync(TestDatabase meanwhile)
    {
        await using var other = meanwhile.NewContext();
        await new UserStore(other).UpdateProfileAsync(Pat, 1, Edited, CancellationToken.None);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add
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
                DefaultAdultCount = 2,
                SessionsValidAfterUtc = Now.AddDays(-1),
            }
        );
        seed.SearchMatrices.AddRange
        (
            Search(10, "Spring"),
            Search(11, "Summer")
        );
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(int id, string name)
    {
        return new SearchMatrix
        {
            Id = Id(id),
            OwnerId = Pat,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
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
