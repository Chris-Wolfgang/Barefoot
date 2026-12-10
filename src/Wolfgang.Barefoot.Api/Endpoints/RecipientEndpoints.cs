using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The address books (ADR 0006 §2; Barefoot#109, Barefoot#122): <c>GET /recipients</c> answers the
/// caller's own, read-only; <c>/users/{userId}/recipients</c> is any user's, which an Admin reads and
/// adds to. The work is done by <see cref="RecipientBook"/>.
/// </summary>
internal static class RecipientEndpoints
{
    internal const string ListOwnOperationId = "listRecipients";

    internal const string ListOfUserOperationId = "listUserRecipients";

    internal const string CreateOperationId = "createUserRecipient";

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

        routes
            .MapGet("/users/{userId:guid}/recipients", ListOfUserAsync)
            .WithName(ListOfUserOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ManageAnyUser);

        routes
            .MapPost("/users/{userId:guid}/recipients", CreateAsync)
            .WithName(CreateOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ManageAnyUser);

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



    /// <summary>
    /// Every recipient in a user's address book, in the order of the addresses.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with <paramref name="userId"/> has signed in.
    /// </exception>
    internal static async Task<Ok<IReadOnlyList<RecipientResponse>>> ListOfUserAsync
    (
        Guid userId,
        RecipientBook book,
        IUserStore users,
        CancellationToken cancellationToken
    )
    {
        await RequireUserAsync(users, userId, cancellationToken).ConfigureAwait(false);

        var recipients = await book
            .ListAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(recipients);
    }



    /// <summary>
    /// Adds a recipient to a user's address book. <c>Location</c> is the address book it was added to.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with <paramref name="userId"/> has signed in; otherwise
    /// what <see cref="RecipientBook.CreateAsync"/> refuses.
    /// </exception>
    internal static async Task<Created<RecipientResponse>> CreateAsync
    (
        Guid userId,
        RecipientRequest request,
        RecipientBook book,
        IUserStore users,
        CancellationToken cancellationToken
    )
    {
        await RequireUserAsync(users, userId, cancellationToken).ConfigureAwait(false);

        var created = await book
            .CreateAsync(userId, request, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Created($"{ApiHost.RoutePrefix}/users/{userId}/recipients", created);
    }



    /// <summary>
    /// Refuses a user nobody has signed in as: their address book cannot hold anything.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with <paramref name="userId"/> has signed in.
    /// </exception>
    private static async Task RequireUserAsync(IUserStore users, Guid userId, CancellationToken cancellationToken)
    {
        var user = await users
            .FindAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            throw new ErrorCodeException(UserErrors.NotFound, userId);
        }
    }
}
