using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Reads which endpoints of an application say who may call them (docs/API-CONVENTIONS.md,
/// Authentication and authorization; Barefoot#61). An endpoint says it with an authorization
/// requirement, which <c>RequirePermission</c> adds, or with <c>AllowAnonymous()</c> and a comment
/// that says why. One that says neither would be open by accident.
/// </summary>
internal static class EndpointAccess
{
    /// <summary>
    /// The route endpoints of <paramref name="routes"/> that declare neither an authorization
    /// requirement nor anonymous access, each as its methods and its route, in route order.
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
        return endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
            || endpoint.Metadata.GetMetadata<IAuthorizeData>() is not null;
    }



    private static string Name(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];

        return $"{(methods.Count == 0 ? "ANY" : string.Join(',', methods))} {endpoint.RoutePattern.RawText}";
    }
}
