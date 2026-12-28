using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The Admin's Runs page (DESIGN §12): <c>GET /runs</c>, the history of runs a page at a time, and
/// <c>GET /runs/current</c>, the run in flight. Both read; neither starts or changes a run.
/// </summary>
internal static class RunsEndpoints
{
    /// <summary>The name of the history operation in the OpenAPI document.</summary>
    internal const string ListOperationId = "listRuns";

    /// <summary>The name of the run-in-flight operation in the OpenAPI document.</summary>
    internal const string CurrentOperationId = "getCurrentRun";



    /// <summary>
    /// Maps <c>GET /runs</c> and <c>GET /runs/current</c>, each for callers who may read runs.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapRuns(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/runs", ListAsync)
            .WithName(ListOperationId)
            .WithTags("Runs")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadRuns);

        routes
            .MapGet("/runs/current", CurrentAsync)
            .WithName(CurrentOperationId)
            .WithTags("Runs")
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadRuns);

        return routes;
    }



    /// <summary>
    /// One page of the runs that are over, the latest first unless the caller names another order.
    /// </summary>
    /// <param name="after">The <c>nextCursor</c> of the page before the one wanted.</param>
    /// <param name="before">The <c>previousCursor</c> of the page after the one wanted.</param>
    /// <param name="sort">The order: <c>started</c>, or <c>-started</c> (the default) for the latest first.</param>
    /// <param name="size">The number of runs wanted. The default is 25 and the cap 200.</param>
    /// <param name="runs">Reads the runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<Page<RunHistoryResponse>>> ListAsync
    (
        string? after,
        string? before,
        string? sort,
        int? size,
        IRunMonitorService runs,
        CancellationToken cancellationToken
    )
    {
        var page = new PageRequest(after, before, sort, size);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return TypedResults.Ok(await runs.ListHistoryAsync(page, cancellationToken).ConfigureAwait(false));
    }



    /// <summary>
    /// The run in progress, or <c>204</c> when there is none.
    /// </summary>
    /// <param name="runs">Reads the runs.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Results<Ok<RunProgressResponse>, NoContent>> CurrentAsync
    (
        IRunMonitorService runs,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var current = await runs.GetCurrentAsync(cancellationToken).ConfigureAwait(false);

        return current is null
            ? TypedResults.NoContent()
            : TypedResults.Ok(current);
    }
}
