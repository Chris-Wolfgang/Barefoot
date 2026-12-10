using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>GET /digests/{id}</c>: one stored digest, exactly as it was or will be mailed (ADR 0006 §5;
/// DESIGN §9; Barefoot#107). A user sees the digests of their own searches; an Admin anyone's.
/// </summary>
internal static class DigestEndpoints
{
    internal const string GetOperationId = "getDigest";



    public static RouteHandlerBuilder MapDigests(this IEndpointRouteBuilder routes)
    {
        return routes
            .MapGet("/digests/{id:guid}", GetAsync)
            .WithName(GetOperationId)
            .WithTags("Digests")
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemWriter.ContentType)
            // Own: a digest belongs to the owner of its search, and the store answers 404 for one the
            // caller may not see, so the permission to read one's own is all the endpoint needs.
            .RequirePermission(Permissions.ReadOwn);
    }



    /// <summary>
    /// The stored subject and bodies of one digest, read with what the caller may see.
    /// </summary>
    /// <param name="id">The delivery.</param>
    /// <param name="content">Reads the stored digest.</param>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    internal static async Task<Ok<DigestContentResponse>> GetAsync
    (
        Guid id,
        DigestContent content,
        ICaller caller,
        CancellationToken cancellationToken
    )
    {
        var visibility = Visibility.Of(caller.PersonId, caller.Roles);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var digest = await content
            .GetAsync(id, visibility, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(digest);
    }
}
