using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The address books (ADR 0006 §2; Barefoot#109, Barefoot#122): <c>GET /recipients</c> answers the
/// caller's own, read-only; <c>/users/{userId}/recipients</c> is any user's, which an Admin reads,
/// adds to, changes and removes from. The work is done by <see cref="RecipientBook"/>.
/// </summary>
internal static class RecipientEndpoints
{
    internal const string ListOwnOperationId = "listRecipients";

    internal const string ListOfUserOperationId = "listUserRecipients";

    internal const string CreateOperationId = "createUserRecipient";

    internal const string UpdateOperationId = "updateUserRecipient";

    internal const string DeleteOperationId = "deleteUserRecipient";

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
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/users/{userId:guid}/recipients", ListOfUserAsync)
            .WithName(ListOfUserOperationId)
            .WithTags(Tag)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ManageAnyUser);

        routes
            .MapPost("/users/{userId:guid}/recipients", CreateAsync)
            .WithName(CreateOperationId)
            .WithTags(Tag)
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

        return routes.MapRecipientChanges();
    }



    /// <summary>
    /// Maps <c>PUT</c> and <c>DELETE /users/{userId}/recipients/{id}</c>, which change a recipient and
    /// remove one, each at the version <c>If-Match</c> names.
    /// </summary>
    private static IEndpointRouteBuilder MapRecipientChanges(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPut
            (
                "/users/{userId:guid}/recipients/{id:guid}",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (
                    Guid userId,
                    Guid id,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    RecipientRequest request,
                    RecipientBook book,
                    HttpContext httpContext,
                    CancellationToken cancellationToken
                ) => UpdateAsync(userId, id, ifMatch, request, book, httpContext, cancellationToken)
            )
            .WithName(UpdateOperationId)
            .WithTags(Tag)
            .WithSummary("Changes the address and name of a recipient, at the version If-Match names; every search naming it follows.")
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
            .RequirePermission(Permissions.ManageAnyUser);

        routes
            .MapDelete
            (
                "/users/{userId:guid}/recipients/{id:guid}",
                (
                    Guid userId,
                    Guid id,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    RecipientBook book,
                    CancellationToken cancellationToken
                ) => DeleteAsync(userId, id, ifMatch, book, cancellationToken)
            )
            .WithName(DeleteOperationId)
            .WithTags(Tag)
            .WithSummary("Removes a recipient, at the version If-Match names, and takes it off every search naming it.")
            .ProducesProblems
            (
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status428PreconditionRequired
            )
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

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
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
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await RequireUserAsync(users, userId, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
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
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await RequireUserAsync(users, userId, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var created = await book
            .CreateAsync(userId, request, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Created($"{ApiHost.RoutePrefix}/users/{userId}/recipients", created);
    }



    /// <summary>
    /// Changes a recipient in a user's address book, at the version <c>If-Match</c> names, and
    /// answers it with its new tag.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>
    /// (<see cref="IfMatch.VersionOf"/>); otherwise what <see cref="RecipientBook.UpdateAsync"/> refuses.
    /// </exception>
    internal static async Task<Ok<RecipientResponse>> UpdateAsync
    (
        Guid userId,
        Guid id,
        string? ifMatch,
        RecipientRequest? request,
        RecipientBook book,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(httpContext);

        var version = IfMatch.VersionOf(ifMatch);

        if (request is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var updated = await book
            .UpdateAsync(userId, id, version, request, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(updated.Version);

        return TypedResults.Ok(updated);
    }



    /// <summary>
    /// Removes a recipient from a user's address book, at the version <c>If-Match</c> names, and
    /// answers <c>204</c>.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>
    /// (<see cref="IfMatch.VersionOf"/>); otherwise what <see cref="RecipientBook.DeleteAsync"/> refuses.
    /// </exception>
    internal static async Task<NoContent> DeleteAsync
    (
        Guid userId,
        Guid id,
        string? ifMatch,
        RecipientBook book,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(book);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await book
            .DeleteAsync(userId, id, IfMatch.VersionOf(ifMatch), cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }



    /// <summary>
    /// Refuses a user nobody has signed in as: their address book cannot hold anything.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: nobody with <paramref name="userId"/> has signed in.
    /// </exception>
    private static async Task RequireUserAsync(IUserStore users, Guid userId, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var user = await users
            .FindAsync(userId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            throw new ErrorCodeException(UserErrors.NotFound, userId);
        }
    }
}
