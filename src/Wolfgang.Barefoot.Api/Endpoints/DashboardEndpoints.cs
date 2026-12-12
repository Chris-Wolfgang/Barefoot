using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The caller's Dashboard (DESIGN §12; Barefoot#112): <c>GET /dashboard</c> answers the status
/// strip, the biggest movers and the latest digest, and <c>GET /dashboard/recent-results</c> the
/// Recent results list, which the screen reads again on its own while a run is in progress.
/// </summary>
internal static class DashboardEndpoints
{
    internal const string GetOperationId = "getDashboard";

    internal const string RecentOperationId = "listRecentResults";

    internal const string Tag = "Dashboard";



    /// <summary>
    /// Maps the Dashboard's two reads, for any caller who may read their own data.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapDashboard(this IEndpointRouteBuilder routes)
    {
        // Lambdas, not method groups: the OpenAPI document would take its words from the methods'
        // XML comments, which are written for this code's readers.
        routes
            .MapGet
            (
                "/dashboard",
                (IDashboardService dashboard, CancellationToken cancellationToken) => GetAsync(dashboard, cancellationToken)
            )
            .WithName(GetOperationId)
            .WithTags(Tag)
            .WithSummary("Reads the caller's status strip, biggest price movers and latest digest.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet
            (
                "/dashboard/recent-results",
                (IDashboardService dashboard, CancellationToken cancellationToken) => ListRecentAsync(dashboard, cancellationToken)
            )
            .WithName(RecentOperationId)
            .WithTags(Tag)
            .WithSummary("Lists the caller's searches on their last ten runs, the latest run first.")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>The caller's status strip, movers and latest digest.</summary>
    internal static async Task<Ok<DashboardResponse>> GetAsync(IDashboardService dashboard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dashboard);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var read = await dashboard
            .GetAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(read);
    }



    /// <summary>The caller's searches on their last ten runs.</summary>
    internal static async Task<Ok<IReadOnlyList<RecentResultResponse>>> ListRecentAsync(IDashboardService dashboard, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(dashboard);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var recent = await dashboard
            .ListRecentResultsAsync(cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(recent);
    }
}
