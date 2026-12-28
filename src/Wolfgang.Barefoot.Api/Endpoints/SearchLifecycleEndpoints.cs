using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /searches/{id}/activate</c>, <c>POST /searches/{id}/deactivate</c> and
/// <c>DELETE /searches/{id}</c>: a search moves between Draft, Active and Inactive, and a Draft that
/// never ran is deleted (DESIGN §4). Each names the version it read in <c>If-Match</c>; the rules are
/// <see cref="ISearchService"/>'s, and what it refuses is answered as a problem detail.
/// </summary>
internal static class SearchLifecycleEndpoints
{
    /// <summary>The name of the activate operation in the OpenAPI document.</summary>
    internal const string ActivateOperationId = "activateSearch";

    /// <summary>The name of the deactivate operation in the OpenAPI document.</summary>
    internal const string DeactivateOperationId = "deactivateSearch";

    /// <summary>The name of the delete operation in the OpenAPI document.</summary>
    internal const string DeleteOperationId = "deleteSearch";

    private const string Tag = "Searches";

    private const string ProblemType = ProblemWriter.ContentType;



    /// <summary>
    /// Maps the three routes.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearchLifecycle(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost("/searches/{id:guid}/activate", ActivateAsync)
            .WithName(ActivateOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status422UnprocessableEntity, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.EditOwnSearches);

        routes
            .MapPost("/searches/{id:guid}/deactivate", DeactivateAsync)
            .WithName(DeactivateOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status409Conflict, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.EditOwnSearches);

        routes
            .MapDelete("/searches/{id:guid}", DeleteAsync)
            .WithName(DeleteOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status409Conflict, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemType)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.EditOwnSearches);

        return routes;
    }



    /// <summary>
    /// Makes a Draft or Inactive search Active, and answers with the search and its new tag.
    /// </summary>
    internal static async Task<Ok<SearchResponse>> ActivateAsync
    (
        Guid id,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        ISearchService searches,
        HttpResponse response,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var search = await searches
            .ActivateAsync(id, IfMatch.VersionOf(ifMatch), cancellationToken)
            .ConfigureAwait(false);

        return Tagged(search, response);
    }



    /// <summary>
    /// Makes an Active search Inactive, and answers with the search and its new tag.
    /// </summary>
    internal static async Task<Ok<SearchResponse>> DeactivateAsync
    (
        Guid id,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        ISearchService searches,
        HttpResponse response,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var search = await searches
            .DeactivateAsync(id, IfMatch.VersionOf(ifMatch), cancellationToken)
            .ConfigureAwait(false);

        return Tagged(search, response);
    }



    /// <summary>
    /// Deletes a Draft that never ran.
    /// </summary>
    internal static async Task<NoContent> DeleteAsync
    (
        Guid id,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        ISearchService searches,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await searches
            .DeleteAsync(id, IfMatch.VersionOf(ifMatch), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }



    /// <summary>
    /// The search as the answer, with its version as the <c>ETag</c>, so the caller's next change
    /// names the version this one made.
    /// </summary>
    private static Ok<SearchResponse> Tagged(SearchResponse search, HttpResponse response)
    {
        response.Headers[HeaderNames.ETag] = EntityTag.Of(search.Version);

        return TypedResults.Ok(search);
    }
}
