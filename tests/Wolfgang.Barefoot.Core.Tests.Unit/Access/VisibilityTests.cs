using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Access;

/// <summary>
/// A caller sees the rows of one owner, or of every owner; a value nobody set sees nothing
/// (Barefoot#60; ADR 0004 §4).
/// </summary>
public sealed class VisibilityTests
{
    private static readonly Guid Me = Guid.Parse("11111111-1111-4111-8111-111111111111");

    private static readonly Guid Other = Guid.Parse("22222222-2222-4222-8222-222222222222");



    [Fact]
    public void Sees_when_the_value_is_of_one_owner_sees_that_owner_alone()
    {
        var visibility = Visibility.OnlyOf(Me);

        Assert.True(visibility.Sees(Me));
        Assert.False(visibility.Sees(Other));
        Assert.False(visibility.Sees(Guid.Empty));
    }



    [Fact]
    public void Sees_when_the_value_is_of_every_owner_sees_each()
    {
        Assert.True(Visibility.EveryOwner.Sees(Me));
        Assert.True(Visibility.EveryOwner.Sees(Other));
        Assert.True(Visibility.EveryOwner.Sees(Guid.Empty));
    }



    [Fact]
    public void Of_when_the_roles_grant_managing_any_user_sees_every_owner()
    {
        Assert.Equal(Visibility.EveryOwner, Visibility.Of(Me, [AppRoles.Viewer, AppRoles.Admin]));
        Assert.Equal(Visibility.EveryOwner, Visibility.Of(personId: null, [AppRoles.Admin]));
    }



    [Theory]
    [InlineData(AppRoles.Editor)]
    [InlineData(AppRoles.Viewer)]
    [InlineData(AppRoles.Scraper)]
    [InlineData("NotARole")]
    public void Of_when_the_roles_do_not_grant_managing_any_user_sees_only_the_signed_in_person(string role)
    {
        Assert.Equal(Visibility.OnlyOf(Me), Visibility.Of(Me, [role]));
    }



    [Fact]
    public void Of_when_nobody_is_signed_in_and_no_role_grants_managing_any_user_sees_nothing()
    {
        Assert.Equal(Visibility.Nothing, Visibility.Of(personId: null, [AppRoles.Scraper]));
        Assert.Equal(Visibility.Nothing, Visibility.Of(personId: null, []));
    }



    [Fact]
    public void Of_when_the_roles_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("roles", () => Visibility.Of(Me, null!));
    }



    [Fact]
    public void Sees_when_nobody_set_the_value_sees_nobody()
    {
        Visibility unset = default;

        Assert.False(unset.Sees(Me));
        Assert.False(unset.Sees(Guid.Empty));
        Assert.Equal(Visibility.Nothing, unset);
    }



    [Fact]
    public void Sees_when_the_owner_is_the_unassigned_user_sees_that_user_and_not_everyone()
    {
        var visibility = Visibility.OnlyOf(Guid.Empty);

        Assert.True(visibility.Sees(Guid.Empty));
        Assert.False(visibility.Sees(Me));
        Assert.NotEqual(Visibility.Nothing, visibility);
        Assert.NotEqual(Visibility.EveryOwner, visibility);
    }



    [Fact]
    public void Searches_when_the_value_is_of_one_owner_keeps_the_searches_of_that_owner()
    {
        var kept = Kept(Visibility.OnlyOf(Me).Searches(), [Search(Me), Search(Other), Search(Me)]);

        Assert.Equal([Me, Me], kept.Select(search => search.OwnerId));
    }



    [Fact]
    public void Searches_when_the_value_is_of_every_owner_keeps_them_all()
    {
        var kept = Kept(Visibility.EveryOwner.Searches(), [Search(Me), Search(Other)]);

        Assert.Equal([Me, Other], kept.Select(search => search.OwnerId));
    }



    [Fact]
    public void Searches_when_nobody_set_the_value_keeps_none()
    {
        var kept = Kept(Visibility.Nothing.Searches(), [Search(Me), Search(Guid.Empty)]);

        Assert.Empty(kept);
    }



    [Fact]
    public void Recipients_when_the_value_is_of_one_owner_keeps_the_recipients_of_that_owner()
    {
        var kept = Kept(Visibility.OnlyOf(Other).Recipients(), [Recipient(Me), Recipient(Other)]);

        Assert.Equal([Other], kept.Select(recipient => recipient.OwnerId));
    }



    [Fact]
    public void Recipients_when_the_value_is_of_every_owner_keeps_them_all()
    {
        var kept = Kept(Visibility.EveryOwner.Recipients(), [Recipient(Me), Recipient(Other)]);

        Assert.Equal([Me, Other], kept.Select(recipient => recipient.OwnerId));
    }



    [Fact]
    public void Recipients_when_nobody_set_the_value_keeps_none()
    {
        var kept = Kept(Visibility.Nothing.Recipients(), [Recipient(Me), Recipient(Guid.Empty)]);

        Assert.Empty(kept);
    }



    private static List<T> Kept<T>(System.Linq.Expressions.Expression<Func<T, bool>> predicate, IEnumerable<T> rows)
    {
        return rows
            .AsQueryable()
            .Where(predicate)
            .ToList();
    }



    private static SearchMatrix Search(Guid owner)
    {
        return new SearchMatrix
        {
            Id = Guid.NewGuid(),
            OwnerId = owner,
            Name = "Winter week",
            NormalizedName = SearchMatrix.NormalizeName("Winter week"),
            Brand = Brand.Sandals,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
        };
    }



    private static Recipient Recipient(Guid owner)
    {
        return new Recipient { Id = Guid.NewGuid(), OwnerId = owner, Address = "pat@example.com", DisplayName = "Pat Example" };
    }
}
