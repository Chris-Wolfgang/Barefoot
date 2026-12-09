using Microsoft.AspNetCore.Authorization;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// The requirement of a permission policy: the signed-in user holds a role that
/// <see cref="Core.Access.RolePermissions"/> grants <see cref="Permission"/> to.
/// </summary>
internal sealed class PermissionRequirement : IAuthorizationRequirement
{
    public PermissionRequirement(Permission permission)
    {
        ArgumentNullException.ThrowIfNull(permission);

        Permission = permission;
    }



    /// <summary>The permission the user must hold.</summary>
    public Permission Permission { get; }
}
