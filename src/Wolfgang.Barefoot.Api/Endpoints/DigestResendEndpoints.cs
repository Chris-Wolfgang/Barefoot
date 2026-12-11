using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>POST /digests/{id}/resend</c>: mails a stored digest again, unchanged, to the address it
/// already went to (DESIGN §9; Barefoot#108). A user may resend a digest of their own search; an
/// Admin anyone's.
/// </summary>
internal static class DigestResendEndpoints
{
    /// <summary>The name of the operation in the OpenAPI document.</summary>
    internal const string OperationId = "resendDigest";

    private const string Tag = "Digests";



    /// <summary>
    /// Maps <c>POST /digests/{id}/resend</c> for callers who read their own data.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapDigestResends(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/digests/{id:guid}/resend",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (Guid id, DigestResend resend, ICaller caller, CancellationToken cancellationToken) =>
                    ResendAsync(id, resend, caller, cancellationToken)
            )
            .WithName(OperationId)
            .WithTags(Tag)
            .WithSummary("Mails the stored digest again, unchanged, and says where its delivery stands.")
            .ProducesProblems
            (
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound
            )
            // Own: a digest belongs to the owner of its search, and the store answers 404 for one the
            // caller may not see, so the permission to read one's own is all the endpoint needs.
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>
    /// Mails the digest again, as far as the caller may see it, and answers its delivery.
    /// </summary>
    /// <param name="id">The delivery.</param>
    /// <param name="resend">Mails stored digests again.</param>
    /// <param name="caller">Who is asking.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="DigestErrors.NotFound"/>: from <see cref="DigestResend"/>.
    /// </exception>
    internal static async Task<Ok<DigestDeliveryResponse>> ResendAsync
    (
        Guid id,
        DigestResend resend,
        ICaller caller,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(resend);
        ArgumentNullException.ThrowIfNull(caller);

        var visibility = Visibility.Of(caller.PersonId, caller.Roles);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var delivery = await resend
            .ResendAsync(id, visibility, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(delivery);
    }
}
