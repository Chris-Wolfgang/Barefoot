using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The people who have signed in (ADR 0004 §8, ADR 0005; Barefoot#120), through
/// <see cref="IUserService"/>: <c>GET /users</c> and <c>GET /users/{id}</c> for an Admin, and
/// <c>GET /users/me</c> for anyone signed in. A single row carries its <c>ETag</c>, and a read that
/// names it in <c>If-None-Match</c> is answered <c>304</c> (ADR 0012 §3).
/// </summary>
internal static class UsersEndpoints
{
    internal const string ListOperationId = "listUsers";

    internal const string GetOperationId = "getUser";

    internal const string GetCurrentOperationId = "getCurrentUser";

    private const string Tag = "Users";

    private const string ProblemType = "application/problem+json";



    /// <summary>
    /// Maps the reads of <c>/users</c>.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapUsers(this IEndpointRouteBuilder routes)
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
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/users/{id:guid}", GetAsync)
            .WithName(GetOperationId)
            .WithTags(Tag)
            .Produces(StatusCodes.Status304NotModified)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemType)
            .RequirePermission(Permissions.ManageUsers);

        return routes;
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

        return TypedResults.Ok(await users.ListAsync(filter, page, cancellationToken).ConfigureAwait(false));
    }



    private static async Task<Results<Ok<UserResponse>, StatusCodeHttpResult>> GetCurrentAsync
    (
        IUserService users,
        HttpContext http,
        CancellationToken cancellationToken
    )
    {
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
        return Tagged(http, await users.GetAsync(id, cancellationToken).ConfigureAwait(false));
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
