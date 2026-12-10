using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /searches</c> creates a search as a Draft and <c>PUT /searches/{id}</c> replaces its
/// definition (DESIGN §4; Barefoot#65, #70). Both hand the definition to <see cref="ISearchService"/>,
/// which runs it through <see cref="SearchValidator"/>: a broken rule is a <c>422</c> with its typed
/// code, answered by <see cref="ProblemExceptionHandler"/> like every other refusal.
/// </summary>
internal static class SearchWriteEndpoints
{
    /// <summary>The name of the create operation in the OpenAPI document.</summary>
    internal const string CreateOperationId = "createSearch";

    /// <summary>The name of the update operation in the OpenAPI document.</summary>
    internal const string UpdateOperationId = "updateSearch";

    /// <summary>The tag both operations are listed under.</summary>
    internal const string Tag = "Searches";

    private const string Collection = "/searches";



    /// <summary>
    /// Maps <c>POST /searches</c> and <c>PUT /searches/{id}</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapSearchWrites(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                Collection,
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (SearchDefinition definition, ISearchService searches, HttpContext httpContext, CancellationToken cancellationToken) =>
                    CreateAsync(definition, searches, httpContext, cancellationToken)
            )
            .WithName(CreateOperationId)
            .WithTags(Tag)
            .WithSummary("Creates a search for the caller, as a Draft.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.EditOwnSearches);

        routes
            .MapPut
            (
                Collection + "/{id:guid}",
                (
                    Guid id,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    SearchDefinition definition,
                    ISearchService searches,
                    HttpContext httpContext,
                    CancellationToken cancellationToken
                ) => UpdateAsync(id, ifMatch, definition, searches, httpContext, cancellationToken)
            )
            .WithName(UpdateOperationId)
            .WithTags(Tag)
            .WithSummary("Replaces a search's definition, at the version If-Match names.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status409Conflict,
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status422UnprocessableEntity,
                StatusCodes.Status428PreconditionRequired
            )
            .RequirePermission(Permissions.EditOwnSearches);

        return routes;
    }



    /// <summary>
    /// Creates a search for the caller as a Draft and answers <c>201</c> with its address and its tag.
    /// </summary>
    /// <param name="definition">What the search looks for.</param>
    /// <param name="searches">The searches the caller may see.</param>
    /// <param name="httpContext">The call, whose response gets the tag.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">What <see cref="ISearchService.CreateAsync"/> refuses.</exception>
    internal static async Task<Created<SearchResponse>> CreateAsync
    (
        SearchDefinition definition,
        ISearchService searches,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var created = await searches
            .CreateAsync(definition, ownerId: null, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(created.Version);

        return TypedResults.Created(LocationOf(created.Id), created);
    }



    /// <summary>
    /// Replaces a search's definition, at the version <c>If-Match</c> names, and answers <c>200</c>
    /// with the search and its new tag.
    /// </summary>
    /// <param name="id">The search.</param>
    /// <param name="ifMatch">The tag the caller read the search at.</param>
    /// <param name="definition">The new definition.</param>
    /// <param name="searches">The searches the caller may see.</param>
    /// <param name="httpContext">The call, whose response gets the tag.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>
    /// (<see cref="VersionOf"/>); otherwise what <see cref="ISearchService.UpdateAsync"/> refuses.
    /// </exception>
    internal static async Task<Ok<SearchResponse>> UpdateAsync
    (
        Guid id,
        string? ifMatch,
        SearchDefinition definition,
        ISearchService searches,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var updated = await searches
            .UpdateAsync(id, VersionOf(ifMatch), definition, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(updated.Version);

        return TypedResults.Ok(updated);
    }



    /// <summary>
    /// The version an <c>If-Match</c> names (ADR 0012 §3). The service compares it with the row's.
    /// </summary>
    /// <param name="ifMatch">The <c>If-Match</c> the caller sent, or <see langword="null"/> for none.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/>: none was sent, or <c>*</c>;
    /// <see cref="PreconditionErrors.Failed"/>: it is not one of this application's tags.
    /// </exception>
    internal static long VersionOf(string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch) || string.Equals(ifMatch.Trim(), "*", StringComparison.Ordinal))
        {
            throw new ErrorCodeException(PreconditionErrors.Required);
        }

        return EntityTag.TryParse(ifMatch, out var version)
            ? version
            : throw new ErrorCodeException(PreconditionErrors.Failed);
    }



    /// <summary>The address of a search, which <c>Location</c> carries.</summary>
    /// <param name="id">The search's id.</param>
    internal static string LocationOf(Guid id)
    {
        return $"{ApiHost.RoutePrefix}{Collection}/{id}";
    }



    /// <summary>Lists, in the OpenAPI document, each status the operation answers with a problem detail.</summary>
    private static RouteHandlerBuilder ProducesProblems(this RouteHandlerBuilder builder, params int[] statuses)
    {
        foreach (var status in statuses)
        {
            builder.Produces<ProblemResponse>(status, ProblemWriter.ContentType);
        }

        return builder;
    }
}
