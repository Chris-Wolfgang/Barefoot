using Microsoft.AspNetCore.Authorization;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// Meets a <see cref="PermissionRequirement"/> when one of the user's role claims is granted the
/// permission by <see cref="RolePermissions"/>, the one table of roles and permissions. A user without
/// such a role is refused (<c>403</c>); one who is not signed in never reaches it (<c>401</c>).
/// </summary>
internal sealed class PermissionHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var roles = context
            .User
            .FindAll(CallerClaims.Role)
            .Select(claim => claim.Value);

        if (RolePermissions.Grants(roles, requirement.Permission))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
