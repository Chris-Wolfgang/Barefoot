using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Access;

public sealed class RolePermissionsTests
{
    [Fact]
    public void Of_when_the_role_is_Admin_holds_every_permission()
    {
        Assert.Equal(Permissions.All.Count, RolePermissions.Of(AppRoles.Admin).Count);
        Assert.All(Permissions.All, permission => Assert.Contains(permission, RolePermissions.Of(AppRoles.Admin)));
    }



    [Fact]
    public void Of_when_the_role_is_a_persons_holds_what_ADR_0005_gives_it()
    {
        Assert.Equal([Permissions.ReadOwn, Permissions.EditOwnSearches], RolePermissions.Of(AppRoles.Editor).OrderBy(Position));
        Assert.Equal([Permissions.ReadOwn], RolePermissions.Of(AppRoles.Viewer));
    }



    [Fact]
    public void Of_when_the_role_is_a_tools_holds_its_own_work_and_nothing_of_a_person()
    {
        Assert.Equal([Permissions.ExecuteRuns, Permissions.WriteCatalogSnapshots], RolePermissions.Of(AppRoles.Scraper).OrderBy(Position));
        Assert.Equal([Permissions.SendDigests, Permissions.ReadDeliveries], RolePermissions.Of(AppRoles.DigestSender).OrderBy(Position));
    }



    [Theory]
    [InlineData("")]
    [InlineData("admin")]
    [InlineData("Owner")]
    public void Of_when_the_role_is_not_one_of_the_table_holds_nothing(string role)
    {
        Assert.Empty(RolePermissions.Of(role));
    }



    [Fact]
    public void Grants_when_one_of_the_roles_holds_the_permission_allows_it()
    {
        Assert.True(RolePermissions.Grants([AppRoles.Viewer, AppRoles.Editor], Permissions.EditOwnSearches));
        Assert.True(RolePermissions.Grants([AppRoles.Admin], Permissions.ManageSettings));
        Assert.True(RolePermissions.Grants([AppRoles.Scraper], Permissions.ExecuteRuns));
    }



    [Fact]
    public void Grants_when_no_role_holds_the_permission_refuses_it()
    {
        Assert.False(RolePermissions.Grants([AppRoles.Viewer], Permissions.EditOwnSearches));
        Assert.False(RolePermissions.Grants([AppRoles.Editor], Permissions.ReadRuns));
        Assert.False(RolePermissions.Grants([AppRoles.Scraper], Permissions.ReadOwn));
        Assert.False(RolePermissions.Grants([AppRoles.DigestSender], Permissions.ExecuteRuns));
        Assert.False(RolePermissions.Grants([], Permissions.ReadOwn));
        Assert.False(RolePermissions.Grants(["Stranger"], Permissions.ReadOwn));
    }



    [Fact]
    public void Grants_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("roles", () => RolePermissions.Grants(null!, Permissions.ReadOwn));
        Assert.Throws<ArgumentNullException>("permission", () => RolePermissions.Grants([AppRoles.Admin], null!));
        Assert.Throws<ArgumentNullException>("role", () => RolePermissions.Of(null!));
    }



    private static int Position(Permission permission)
    {
        return Permissions.All
            .ToList()
            .IndexOf(permission);
    }
}
