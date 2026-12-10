using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The address books (ADR 0006 §2; Barefoot#109, Barefoot#122): <c>GET /recipients</c> answers the
/// caller's own, read-only. The work is done by <see cref="RecipientBook"/>.
/// </summary>
internal static class RecipientEndpoints
{
    internal const string ListOwnOperationId = "listRecipients";

    internal const string Tag = "Recipients";



    /// <summary>
    /// Maps the routes of the address books.
    /// </summary>
    /// <param name="routes">The group the routes are mapped in.</param>
    public static IEndpointRouteBuilder MapRecipients(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/recipients", ListOwnAsync)
            .WithName(ListOwnOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ReadOwn);

        return routes;
    }



    /// <summary>
    /// Every recipient in the caller's own address book, in the order of the addresses.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the caller is not a person (no <c>oid</c>).
    /// </exception>
    internal static async Task<Ok<IReadOnlyList<RecipientResponse>>> ListOwnAsync
    (
        RecipientBook book,
        ICaller caller,
        CancellationToken cancellationToken
    )
    {
        var ownerId = caller.PersonId ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

        var recipients = await book
            .ListAsync(ownerId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(recipients);
    }
}
