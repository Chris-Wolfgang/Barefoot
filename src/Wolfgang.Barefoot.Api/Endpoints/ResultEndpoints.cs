using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The reads of the Results screen (DESIGN §12, Results): the run picker of a search, the summary
/// of one run, and one page of what it found. A caller reads the results of the searches they see,
/// and any other is answered as not found (<see cref="IResultService"/>).
/// </summary>
internal static class ResultEndpoints
{
    /// <summary>The operation of <c>GET /searches/{searchId}/runs</c>: the run picker.</summary>
    internal const string ListRunsOperationId = "listSearchRuns";



    /// <summary>The operation of <c>GET /results/{searchRunId}/summary</c>.</summary>
    internal const string SummaryOperationId = "getResultSummary";



    /// <summary>The operation of <c>GET /results/{searchRunId}</c>: one page of the grid.</summary>
    internal const string ListOperationId = "listResults";



    /// <summary>
    /// The operation of <c>GET /flight-sets/{flightSetId}/options</c>: one page of a departure
    /// airport's round trips, the cheapest first.
    /// </summary>
    internal const string ListFlightOptionsOperationId = "listFlightOptions";



    private const string Tag = "Results";



    private const string ProblemType = ProblemWriter.ContentType;



    /// <summary>
    /// Maps the four reads, each for a caller who may read their own data.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapResults(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/searches/{searchId:guid}/runs", ListRunsAsync)
            .WithName(ListRunsOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/results/{searchRunId:guid}/summary", GetSummaryAsync)
            .WithName(SummaryOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/results/{searchRunId:guid}", ListAsync)
            .WithName(ListOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/flight-sets/{flightSetId:guid}/options", ListFlightOptionsAsync)
            .WithName(ListFlightOptionsOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    private static async Task<Ok<Page<ResultRunResponse>>> ListRunsAsync
    (
        Guid searchId,
        string? after,
        string? before,
        string? sort,
        int? size,
        IResultService results,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await results
            .ListRunsAsync(searchId, new PageRequest(after, before, sort, size), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(page);
    }



    private static async Task<Ok<ResultSummaryResponse>> GetSummaryAsync
    (
        Guid searchRunId,
        IResultService results,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var summary = await results
            .GetSummaryAsync(searchRunId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(summary);
    }



    /// <summary>
    /// One page of the grid. Without a <paramref name="scope"/>, only the rows that pass the
    /// digest filters are listed.
    /// </summary>
    private static async Task<Ok<Page<ResultRowResponse>>> ListAsync
    (
        Guid searchRunId,
        ResultScope? scope,
        string? find,
        string? after,
        string? before,
        string? sort,
        int? size,
        IResultService results,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await results
            .ListAsync
            (
                searchRunId,
                scope ?? ResultScope.MatchingFilters,
                find,
                new PageRequest(after, before, sort, size),
                cancellationToken
            )
            .ConfigureAwait(false);

        return TypedResults.Ok(page);
    }



    /// <summary>
    /// One page of a flight set's round trips. Without a <paramref name="size"/>, the page holds as
    /// many as the setting <c>results.flight_options_page_size</c> says.
    /// </summary>
    private static async Task<Ok<Page<FlightOptionResponse>>> ListFlightOptionsAsync
    (
        Guid flightSetId,
        string? after,
        string? before,
        string? sort,
        int? size,
        IResultService results,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await results
            .ListFlightOptionsAsync(flightSetId, new PageRequest(after, before, sort, size), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(page);
    }
}
