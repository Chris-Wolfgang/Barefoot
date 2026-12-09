using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

public sealed class PermissionHandlerTests
{
    [Fact]
    public async Task HandleAsync_when_a_role_of_the_user_is_granted_the_permission_succeeds()
    {
        var context = await HandleAsync(Permissions.EditOwnSearches, AppRoles.Viewer, AppRoles.Editor);

        Assert.True(context.HasSucceeded);
    }



    [Fact]
    public async Task HandleAsync_when_no_role_of_the_user_is_granted_the_permission_does_not_succeed()
    {
        var context = await HandleAsync(Permissions.EditOwnSearches, AppRoles.Viewer);

        Assert.False(context.HasSucceeded);
        Assert.False(context.HasFailed);
    }



    [Fact]
    public async Task HandleAsync_when_the_user_has_no_role_does_not_succeed()
    {
        var context = await HandleAsync(Permissions.ReadOwn);

        Assert.False(context.HasSucceeded);
    }



    [Fact]
    public async Task HandleAsync_when_a_granted_role_is_in_another_claim_type_does_not_succeed()
    {
        var requirement = new PermissionRequirement(Permissions.ReadOwn);
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, AppRoles.Admin)], "test"));
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionHandler().HandleAsync(context);

        Assert.False(context.HasSucceeded);
    }



    [Fact]
    public void Constructor_when_given_no_permission_throws()
    {
        Assert.Throws<ArgumentNullException>("permission", () => new PermissionRequirement(null!));
    }



    private static async Task<AuthorizationHandlerContext> HandleAsync(Permission permission, params string[] roles)
    {
        var requirement = new PermissionRequirement(permission);
        var claims = roles.Select(role => new Claim(CallerClaims.Role, role));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        var context = new AuthorizationHandlerContext([requirement], user, resource: null);

        await new PermissionHandler().HandleAsync(context);

        return context;
    }
}
