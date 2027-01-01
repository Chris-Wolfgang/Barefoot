using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /readiness</c>: where the API stands with its database. It is always answerable, and a
/// call is a request in ADR 0001's sense: it starts a probe when the state calls for one.
/// </summary>
internal static class ReadinessEndpoint
{
    internal const string OperationId = "getReadiness";



    /// <summary>
    /// Maps <c>GET /readiness</c>, the operation of the contract. It is mapped at the root, outside the
    /// version prefix (ADR 0017 §10).
    /// </summary>
    /// <param name="routes">The routes at the root.</param>
    public static RouteHandlerBuilder MapReadiness(this IEndpointRouteBuilder routes)
    {
        return MapAnonymous(routes)
            .WithName(OperationId);
    }



    /// <summary>
    /// Maps the copy of <c>GET /readiness</c> under the version prefix, for the clients built before the
    /// operation moved to the root (Barefoot#913). It is not in the OpenAPI document, and it goes with
    /// <c>v0</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static RouteHandlerBuilder MapReadinessCopy(this IEndpointRouteBuilder routes)
    {
        return MapAnonymous(routes)
            .ExcludeFromDescription();
    }



    private static RouteHandlerBuilder MapAnonymous(IEndpointRouteBuilder routes)
    {
        return routes
            .MapGet
            (
                "/readiness",
                (DatabaseReadiness readiness) =>
                {
                    readiness.Check();

                    return TypedResults.Ok(ReadinessReport.ResponseOf(readiness));
                }
            )
            .WithTags("Readiness")
            // Anonymous: a host shows "Warming up" before anyone has signed in, and the answer holds
            // no data, only the state and what a data endpoint would say about it.
            .AllowAnonymous();
    }
}
