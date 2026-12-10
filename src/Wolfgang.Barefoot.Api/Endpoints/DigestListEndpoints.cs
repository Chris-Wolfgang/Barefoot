using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The digest lists (DESIGN §9; ADR 0006 §5; Barefoot#107, Barefoot#110): <c>GET /digests/mine</c>,
/// a user's own digests, and <c>GET /digests</c>, every delivery for an Admin. Each row says where
/// its delivery stands; the bodies are read one digest at a time. Both are paged (ADR 0012 §5),
/// newest first unless <c>sort</c> says otherwise, and narrowed by search, by the UTC days the
/// digests were stored on, by text and to the undelivered ones.
/// </summary>
internal static class DigestListEndpoints
{
    internal const string ListMineOperationId = "listMyDigests";

    internal const string ListOperationId = "listDigests";



    public static IEndpointRouteBuilder MapDigestLists(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/digests/mine", ListMineAsync)
            .WithName(ListMineOperationId)
            .WithTags("Digests")
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            // Own: the list holds only the digests of the caller's own searches.
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/digests", ListAsync)
            .WithName(ListOperationId)
            .WithTags("Digests")
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            // Any user's: the list holds every owner's digests, which Visibility grants only with this
            // permission.
            .RequirePermission(Permissions.ManageAnyUser);

        return routes;
    }



    /// <summary>
    /// One page of the caller's own digests.
    /// </summary>
    /// <param name="query">What to narrow the list to and which page, from the query string.</param>
    /// <param name="list">Lists the digests.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<Page<DigestDeliveryResponse>>> ListMineAsync
    (
        [AsParameters] DigestListQuery query,
        DigestList list,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var digests = await list
            .ListMineAsync(query.Filter, query.Page, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(digests);
    }



    /// <summary>
    /// One page of every digest the caller sees: every owner's, for an Admin.
    /// </summary>
    /// <param name="query">What to narrow the list to and which page, from the query string.</param>
    /// <param name="list">Lists the digests.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<Page<DigestDeliveryResponse>>> ListAsync
    (
        [AsParameters] DigestListQuery query,
        DigestList list,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var digests = await list
            .ListAsync(query.Filter, query.Page, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(digests);
    }
}
