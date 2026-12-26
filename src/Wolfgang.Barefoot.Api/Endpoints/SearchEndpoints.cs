using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /searches</c> and <c>GET /searches/{id}</c>: the searches the caller sees (DESIGN §4). An
/// Editor or a Viewer sees their own; an Admin sees every owner's and can narrow the list to one.
/// </summary>
internal static class SearchEndpoints
{
    /// <summary>The name of the list operation in the OpenAPI document.</summary>
    internal const string ListOperationId = "listSearches";

    /// <summary>The name of the read operation in the OpenAPI document.</summary>
    internal const string GetOperationId = "getSearch";

    /// <summary>What a data response says about caching (ADR 0012 §3): revalidate, never store for others.</summary>
    internal const string CacheControl = "private, no-cache";

    private const string Tag = "Searches";

    private const string ProblemContentType = ProblemWriter.ContentType;



    /// <summary>
    /// Maps the reads of searches.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearches(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/searches", ListAsync)
            .WithName(ListOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemContentType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemContentType)
            // Every role that reads its own searches holds it; what each caller sees is decided by
            // the service (Visibility.Of), so an Admin's ownerId reaches another owner's searches.
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/searches/{id:guid}", GetAsync)
            .WithName(GetOperationId)
            .WithTags(Tag)
            .Produces(StatusCodes.Status304NotModified)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemContentType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemContentType)
            // A search the caller may not see is answered 404, as one that does not exist.
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>
    /// One page of the searches the caller sees, narrowed by status, by text, or to one owner.
    /// </summary>
    internal static async Task<Ok<Page<SearchResponse>>> ListAsync
    (
        HttpResponse response,
        ISearchService searches,
        SearchStatus? status,
        string? find,
        Guid? ownerId,
        string? after,
        string? before,
        string? sort,
        int? size,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await searches
            .ListAsync
            (
                new SearchFilter(status, find, ownerId),
                new PageRequest(after, before, sort, size),
                cancellationToken
            )
            .ConfigureAwait(false);

        response.Headers.CacheControl = CacheControl;

        return TypedResults.Ok(page);
    }



    /// <summary>
    /// One search, with its version as a strong ETag; <c>304</c> when <c>If-None-Match</c> names it.
    /// </summary>
    internal static async Task<Results<Ok<SearchResponse>, StatusCodeHttpResult>> GetAsync
    (
        Guid id,
        HttpContext httpContext,
        ISearchService searches,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var search = await searches
            .GetAsync(id, cancellationToken)
            .ConfigureAwait(false);

        var response = httpContext.Response;
        response.Headers.ETag = EntityTag.Of(search.Version);
        response.Headers.CacheControl = CacheControl;

        if (IfNoneMatch.Names(httpContext.Request, search.Version))
        {
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);
        }

        return TypedResults.Ok(search);
    }
}
