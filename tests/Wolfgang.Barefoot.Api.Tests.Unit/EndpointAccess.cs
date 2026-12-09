using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Reads which endpoints of an application say who may call them (docs/API-CONVENTIONS.md,
/// Authentication and authorization; Barefoot#61). An endpoint says it with the policy of a permission,
/// which <c>RequirePermission</c> adds, or with <c>AllowAnonymous()</c> and a comment that says why. Any
/// other authorization (a bare <c>RequireAuthorization()</c>, a role, another policy) does not count: the
/// permissions are the one place access is decided.
/// </summary>
internal static class EndpointAccess
{
    private static readonly HashSet<string> PermissionPolicyNames = Permissions
        .All
        .Select(PermissionPolicies.NameOf)
        .ToHashSet(StringComparer.Ordinal);



    /// <summary>
    /// The route endpoints of <paramref name="routes"/> that declare neither the policy of a permission
    /// nor anonymous access, each as its methods and its route, in route order. An endpoint that names
    /// any other authorization as well is reported too.
    /// </summary>
    /// <param name="routes">The application whose endpoints are read.</param>
    public static IReadOnlyList<string> UndeclaredIn(IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        return routes
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => !Declares(endpoint))
            .Select(Name)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    private static bool Declares(RouteEndpoint endpoint)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return true;
        }

        var authorization = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();

        return authorization.Count > 0 && authorization.All(IsPermissionPolicy);
    }



    private static bool IsPermissionPolicy(IAuthorizeData data)
    {
        return data.Roles is null
            && data.AuthenticationSchemes is null
            && PermissionPolicyNames.Contains(data.Policy ?? string.Empty);
    }



    private static string Name(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];

        return $"{(methods.Count == 0 ? "ANY" : string.Join(',', methods))} {endpoint.RoutePattern.RawText}";
    }
}
