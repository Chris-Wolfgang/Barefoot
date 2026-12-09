using Microsoft.AspNetCore.Authorization;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// One authorization policy per permission in <see cref="Permissions.All"/>, and the way an endpoint
/// asks for one: <see cref="RequirePermission{TBuilder}"/>.
/// </summary>
/// <example>
/// <code>
/// app
///     .MapGet("/searches", ListSearchesAsync)
///     .RequirePermission(Permissions.ReadOwn);
/// </code>
/// </example>
internal static class PermissionPolicies
{
    /// <summary>What every permission policy's name starts with.</summary>
    public const string Prefix = "permission:";



    /// <summary>The name of the policy of <paramref name="permission"/>.</summary>
    public static string NameOf(Permission permission)
    {
        ArgumentNullException.ThrowIfNull(permission);

        return Prefix + permission.Name;
    }



    /// <summary>
    /// Adds a policy for each permission: the user is signed in and meets its
    /// <see cref="PermissionRequirement"/>.
    /// </summary>
    public static void AddPermissionPolicies(this AuthorizationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        foreach (var permission in Permissions.All)
        {
            options.AddPolicy
            (
                NameOf(permission),
                policy => policy
                    .RequireAuthenticatedUser()
                    .AddRequirements(new PermissionRequirement(permission))
            );
        }
    }



    /// <summary>
    /// Lets only a caller who holds <paramref name="permission"/> reach the endpoint or group.
    /// </summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, Permission permission)
        where TBuilder : IEndpointConventionBuilder
    {
        return builder.RequireAuthorization(NameOf(permission));
    }
}
