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



    public static RouteHandlerBuilder MapReadiness(this IEndpointRouteBuilder routes)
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
            .WithName(OperationId)
            .WithTags("Readiness")
            // Anonymous: a host shows "Warming up" before anyone has signed in, and the answer holds
            // no data, only the state and what a data endpoint would say about it.
            .AllowAnonymous();
    }
}
