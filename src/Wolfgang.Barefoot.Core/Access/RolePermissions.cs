using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Access;

/// <summary>
/// The one table that says which roles hold which permissions (ADR 0005).
/// </summary>
public static class RolePermissions
{
    private static readonly Dictionary<string, IReadOnlySet<Permission>> Table = new(StringComparer.Ordinal)
    {
        [AppRoles.Admin] = Permissions.All.ToHashSet(),
        [AppRoles.Editor] = new HashSet<Permission> { Permissions.ReadOwn, Permissions.EditOwnSearches },
        [AppRoles.Viewer] = new HashSet<Permission> { Permissions.ReadOwn },
        [AppRoles.Scraper] = new HashSet<Permission> { Permissions.ExecuteRuns, Permissions.WriteCatalogSnapshots },
        [AppRoles.DigestSender] = new HashSet<Permission> { Permissions.SendDigests, Permissions.ReadDeliveries },
    };

    private static readonly IReadOnlySet<Permission> Nothing = new HashSet<Permission>();



    /// <summary>
    /// The permissions a role holds. A role this table does not know holds none.
    /// </summary>
    /// <param name="role">The role's name, as the claim carries it.</param>
    public static IReadOnlySet<Permission> Of(string role)
    {
        ArgumentNullException.ThrowIfNull(role);

        return Table.GetValueOrDefault(role, Nothing);
    }



    /// <summary>
    /// Whether a caller with these roles may do what the permission allows.
    /// </summary>
    /// <param name="roles">The caller's roles, as the claims carry them.</param>
    /// <param name="permission">The permission an endpoint declares.</param>
    public static bool Grants(IEnumerable<string> roles, Permission permission)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(permission);

        return roles.Any(role => Of(role).Contains(permission));
    }
}
