using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /users/{userId}/searches</c>: an Admin creates a search owned by someone else, such as a
/// Viewer, as a Draft (ADR 0004 §8; Barefoot#121). The search counts against its owner's limit and its
/// digest goes to the owner. The owner must have signed in and accepted the terms in force; the work
/// is done by <see cref="ISearchService.CreateAsync"/>.
/// </summary>
internal static class SearchForOwnerEndpoints
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "createUserSearch";



    /// <summary>
    /// Maps <c>POST /users/{userId}/searches</c> for callers who manage any user.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearchesForOwners(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/users/{userId:guid}/searches",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid userId, SearchDefinition definition, ISearchService searches, HttpContext httpContext, CancellationToken cancellationToken) =>
                    CreateAsync(userId, definition, searches, httpContext, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags(SearchWriteEndpoints.Tag)
            .WithSummary("Creates a search owned by the user, as a Draft. The user must have signed in and accepted the terms.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.ManageAnyUser);

        return routes;
    }



    /// <summary>
    /// Creates a search owned by <paramref name="userId"/> as a Draft and answers <c>201</c> with its
    /// address and its tag.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: no definition was sent; otherwise what
    /// <see cref="ISearchService.CreateAsync"/> refuses.
    /// </exception>
    internal static async Task<Created<SearchResponse>> CreateAsync
    (
        Guid userId,
        SearchDefinition? definition,
        ISearchService searches,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(searches);
        ArgumentNullException.ThrowIfNull(httpContext);

        if (definition is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var created = await searches
            .CreateAsync(definition, userId, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(created.Version);

        return TypedResults.Created(SearchWriteEndpoints.LocationOf(created.Id), created);
    }
}
