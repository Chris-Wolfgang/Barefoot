using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Access;

public sealed class PermissionsTests
{
    [Fact]
    public void All_when_read_lists_every_permission_once_by_name()
    {
        string[] names =
        [
            "own.read",
            "searches.edit_own",
            "runs.execute",
            "catalog.write_snapshots",
            "digests.send",
            "deliveries.read",
            "runs.read",
            "users.manage_data",
            "reference_data.manage",
            "users.manage",
            "settings.manage",
            "issues.resolve",
        ];

        Assert.Equal(names, Permissions.All.Select(permission => permission.Name));
    }



    [Fact]
    public void All_when_read_holds_the_named_members()
    {
        Assert.Same(Permissions.ReadOwn, Permissions.All[0]);
        Assert.Same(Permissions.EditOwnSearches, Permissions.All[1]);
        Assert.Same(Permissions.ExecuteRuns, Permissions.All[2]);
        Assert.Same(Permissions.WriteCatalogSnapshots, Permissions.All[3]);
        Assert.Same(Permissions.SendDigests, Permissions.All[4]);
        Assert.Same(Permissions.ReadDeliveries, Permissions.All[5]);
        Assert.Same(Permissions.ReadRuns, Permissions.All[6]);
        Assert.Same(Permissions.ManageAnyUser, Permissions.All[7]);
        Assert.Same(Permissions.ManageReferenceData, Permissions.All[8]);
        Assert.Same(Permissions.ManageUsers, Permissions.All[9]);
        Assert.Same(Permissions.ManageSettings, Permissions.All[10]);
        Assert.Same(Permissions.ResolveIssues, Permissions.All[11]);
    }



    [Fact]
    public void All_when_read_gives_every_permission_a_description()
    {
        Assert.All(Permissions.All, permission => Assert.EndsWith(".", permission.Description, StringComparison.Ordinal));
    }



    [Fact]
    public void AppRoles_when_read_names_the_five_roles_of_ADR_0005()
    {
        Assert.Equal(["Admin", "Editor", "Viewer", "Scraper", "DigestSender"], AppRoles.All);
        Assert.Equal("Admin", AppRoles.Admin);
        Assert.Equal("Editor", AppRoles.Editor);
        Assert.Equal("Viewer", AppRoles.Viewer);
        Assert.Equal("Scraper", AppRoles.Scraper);
        Assert.Equal("DigestSender", AppRoles.DigestSender);
    }
}
