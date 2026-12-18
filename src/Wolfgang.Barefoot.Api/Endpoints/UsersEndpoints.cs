using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Compression;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The people who have signed in (ADR 0004 §8, ADR 0005; Barefoot#120), through
/// <see cref="IUserService"/>: <c>GET /users</c> and <c>GET /users/{id}</c> for an Admin, and
/// <c>GET /users/me</c> for anyone signed in; the caller's own sign-in, acceptance of the terms and
/// profile; and Sign out everywhere for an Admin. A single row carries its <c>ETag</c>: a read that
/// names it in <c>If-None-Match</c> is answered <c>304</c>, and a change names the version it read
/// in <c>If-Match</c> (ADR 0012 §3).
/// </summary>
internal static class UsersEndpoints
{
    internal const string ListOperationId = "listUsers";

    internal const string GetOperationId = "getUser";

    internal const string GetCurrentOperationId = "getCurrentUser";

    internal const string SignInOperationId = "signInCurrentUser";

    internal const string AcceptDisclaimerOperationId = "acceptTerms";

    internal const string UpdateProfileOperationId = "updateCurrentUserProfile";

    internal const string SignOutEverywhereOperationId = "signOutUserEverywhere";

    private const string Tag = "Users";

    private const string ProblemType = "application/problem+json";



    /// <summary>
    /// Maps <c>/users</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder routes)
    {
        MapReads(routes);
        MapChanges(routes);

        return routes;
    }



    private static void MapReads(IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/users", ListAsync)
            .WithName(ListOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .RequirePermission(Permissions.ManageUsers);

        // Before the route of an id, which only takes a Guid, so "me" is never read as one.
        routes
            .MapGet("/users/me", GetCurrentAsync)
            .WithName(GetCurrentOperationId)
            .WithTags(Tag)
            .Produces(StatusCodes.Status304NotModified)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            // Every person role holds it: a Viewer reads their own row too.
            .RequirePermission(Permissions.ReadOwn)
            .WithoutResponseCompression();

        routes
            .MapGet("/users/{id:guid}", GetAsync)
            .WithName(GetOperationId)
            .WithTags(Tag)
            .Produces(StatusCodes.Status304NotModified)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .RequirePermission(Permissions.ManageUsers);
    }



    private static void MapChanges(IEndpointRouteBuilder routes)
    {
        routes
            .MapPost("/users/me/sign-in", SignInAsync)
            .WithName(SignInOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            // Every person role holds it; a service principal holds none and is refused.
            .RequirePermission(Permissions.ReadOwn)
            .WithoutResponseCompression();

        routes
            .MapPost("/users/me/terms", AcceptDisclaimerAsync)
            .WithName(AcceptDisclaimerOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status422UnprocessableEntity, ProblemType)
            // A Viewer accepts the terms too: it is their own row.
            .RequirePermission(Permissions.ReadOwn)
            .WithoutResponseCompression();

        routes
            .MapPut("/users/me/profile", UpdateProfileAsync)
            .WithName(UpdateProfileOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status422UnprocessableEntity, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemType)
            // A Viewer sets their own time zone and party too: it is their own row.
            .RequirePermission(Permissions.ReadOwn)
            .WithoutResponseCompression();

        routes
            .MapPost("/users/{id:guid}/sign-out-everywhere", SignOutEverywhereAsync)
            .WithName(SignOutEverywhereOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemType)
            .RequirePermission(Permissions.ManageUsers)
            .WithoutResponseCompression();
    }



    // The query is named member by member, so that the contract names it in camelCase as the
    // records of the contract are written.
    private static async Task<Ok<Page<UserResponse>>> ListAsync
    (
        IUserService users,
        string? find,
        bool? canOwnSearchOnly,
        string? after,
        string? before,
        string? sort,
        int? size,
        CancellationToken cancellationToken
    )
    {
        var filter = new UserFilter(find, canOwnSearchOnly ?? false);
        var page = new PageRequest(after, before, sort, size);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return TypedResults.Ok(await users.ListAsync(filter, page, cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Results<Ok<UserResponse>, StatusCodeHttpResult>> GetCurrentAsync
    (
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Tagged(http, await users.GetCurrentAsync(cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Results<Ok<UserResponse>, StatusCodeHttpResult>> GetAsync
    (
        Guid id,
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Tagged(http, await users.GetAsync(id, cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Ok<UserResponse>> SignInAsync
    (
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Changed(http, await users.SignInAsync(cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Ok<UserResponse>> AcceptDisclaimerAsync
    (
        AcceptDisclaimerRequest request,
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Changed(http, await users.AcceptDisclaimerAsync(request, cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Ok<UserResponse>> UpdateProfileAsync
    (
        UpdateProfileRequest request,
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        var version = VersionRead(http);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Changed(http, await users.UpdateProfileAsync(version, request, cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Ok<UserResponse>> SignOutEverywhereAsync
    (
        Guid id,
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
        var version = VersionRead(http);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return Changed(http, await users.SignOutEverywhereAsync(id, version, cancellationToken).ConfigureAwait(false));
    }



    /// <summary>
    /// The version the caller read, from <c>If-Match</c>: <c>428</c> when there is none or it is
    /// <c>*</c>, <c>412</c> when it is not a tag this API gives.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>.
    /// </exception>
    internal static long VersionRead(HttpContext http)
    {
        var sent = http.Request.Headers.IfMatch.ToString();

        if (string.IsNullOrWhiteSpace(sent) || string.Equals(sent.Trim(), "*", StringComparison.Ordinal))
        {
            throw new ErrorCodeException(PreconditionErrors.Required);
        }

        return EntityTag.TryParse(sent, out var version)
            ? version
            : throw new ErrorCodeException(PreconditionErrors.Failed);
    }



    /// <summary>
    /// A changed row with its new <c>ETag</c>.
    /// </summary>
    private static Ok<UserResponse> Changed(HttpContext http, UserResponse user)
    {
        http.Response.Headers.ETag = EntityTag.Of(user.Version);

        return TypedResults.Ok(user);
    }



    /// <summary>
    /// The row with its <c>ETag</c>, or <c>304</c> when the caller already holds that version.
    /// </summary>
    internal static Results<Ok<UserResponse>, StatusCodeHttpResult> Tagged(HttpContext http, UserResponse user)
    {
        var tag = EntityTag.Of(user.Version);
        http.Response.Headers.ETag = tag;

        var held = http
            .Request
            .GetTypedHeaders()
            .IfNoneMatch
            .Any(sent => sent.Tag.Equals(tag, StringComparison.Ordinal) || sent.Tag.Equals("*", StringComparison.Ordinal));

        return held
            ? TypedResults.StatusCode(StatusCodes.Status304NotModified)
            : TypedResults.Ok(user);
    }
}
