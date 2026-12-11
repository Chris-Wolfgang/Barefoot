using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>/settings</c>: the settings registry as an Admin reads and changes it (ADR 0011 §2 and §5), through
/// <see cref="ISettingService"/>.
/// </summary>
internal static class SettingsEndpoints
{
    internal const string ListOperationId = "listSettings";

    internal const string GetOperationId = "getSetting";

    internal const string SetOperationId = "setSetting";

    internal const string ResetOperationId = "resetSetting";

    /// <summary>What a data response says about keeping it: the caller may, and checks with the API first (ADR 0012 §3).</summary>
    internal const string PrivateNoCache = "private, no-cache";

    private const string Tag = "Settings";



    public static IEndpointRouteBuilder MapSettings(this IEndpointRouteBuilder routes)
    {
        routes
            .MapGet("/settings", ListAsync)
            .WithName(ListOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            .RequirePermission(Permissions.ManageSettings);

        routes
            .MapGet("/settings/{key}", GetAsync)
            .WithName(GetOperationId)
            .WithTags(Tag)
            .Produces(StatusCodes.Status304NotModified)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemWriter.ContentType)
            .RequirePermission(Permissions.ManageSettings);

        routes
            .MapPut("/settings/{key}", SetAsync)
            .WithName(SetOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status400BadRequest, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status422UnprocessableEntity, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemWriter.ContentType)
            .RequirePermission(Permissions.ManageSettings);

        routes
            .MapDelete("/settings/{key}", ResetAsync)
            .WithName(ResetOperationId)
            .WithTags(Tag)
            .Produces<ProblemResponse>(StatusCodes.Status401Unauthorized, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status403Forbidden, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status404NotFound, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status412PreconditionFailed, ProblemWriter.ContentType)
            .Produces<ProblemResponse>(StatusCodes.Status428PreconditionRequired, ProblemWriter.ContentType)
            .RequirePermission(Permissions.ManageSettings);

        return routes;
    }



    /// <summary>Every setting of the registry, with its value, default and description.</summary>
    internal static async Task<Ok<IReadOnlyList<SettingResponse>>> ListAsync
    (
        ISettingService settings,
        HttpResponse response,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the handler resumes on (ConfigureAwait) changes nothing a test can see.
        var all = await settings
            .ListAsync(cancellationToken)
            .ConfigureAwait(false);

        response.Headers.CacheControl = PrivateNoCache;

        return TypedResults.Ok(all);
    }



    /// <summary>
    /// One setting, with its version as the ETag. An <c>If-None-Match</c> that names that version is
    /// answered <c>304</c> with no body.
    /// </summary>
    internal static async Task<Results<Ok<SettingResponse>, StatusCodeHttpResult>> GetAsync
    (
        string key,
        ISettingService settings,
        HttpRequest request,
        HttpResponse response,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the handler resumes on (ConfigureAwait) changes nothing a test can see.
        var setting = await settings
            .GetAsync(key, cancellationToken)
            .ConfigureAwait(false);

        response.Headers.ETag = EntityTag.Of(setting.Version);
        response.Headers.CacheControl = PrivateNoCache;

        if (EntityTag.TryParse(request.Headers.IfNoneMatch.ToString(), out var named) && named == setting.Version)
        {
            return TypedResults.StatusCode(StatusCodes.Status304NotModified);
        }

        return TypedResults.Ok(setting);
    }



    /// <summary>
    /// Stores a value for one setting, if it is still at the version <c>If-Match</c> names
    /// (ADR 0011 §5; ADR 0012 §3). A setting with no stored value is at version 0. The answer is the
    /// setting as stored, with its new version as the ETag.
    /// </summary>
    /// <remarks>
    /// No <c>If-Match</c>, or <c>*</c>, is <c>428</c>. A tag that is not one of this application's is
    /// <c>412</c>, as is one that names a version the setting is no longer at.
    /// </remarks>
    internal static async Task<Ok<SettingResponse>> SetAsync
    (
        string key,
        SetSettingRequest body,
        ISettingService settings,
        HttpRequest request,
        HttpResponse response,
        CancellationToken cancellationToken
    )
    {
        var version = VersionOf(request.Headers.IfMatch.ToString());

        // Stryker disable once Boolean : which context the rest of the handler resumes on (ConfigureAwait) changes nothing a test can see.
        var setting = await settings
            .SetAsync(key, version, body, cancellationToken)
            .ConfigureAwait(false);

        response.Headers.ETag = EntityTag.Of(setting.Version);
        response.Headers.CacheControl = PrivateNoCache;

        return TypedResults.Ok(setting);
    }



    /// <summary>
    /// Removes the stored value of one setting, if it is still at the version <c>If-Match</c> names,
    /// so the setting falls back to its default (ADR 0011 §5; ADR 0012 §3). The answer is <c>204</c>.
    /// </summary>
    /// <remarks>
    /// No <c>If-Match</c>, or <c>*</c>, is <c>428</c>. A tag that is not one of this application's is
    /// <c>412</c>, as is one that names a version the setting is no longer at.
    /// </remarks>
    internal static async Task<NoContent> ResetAsync
    (
        string key,
        ISettingService settings,
        HttpRequest request,
        CancellationToken cancellationToken
    )
    {
        var version = VersionOf(request.Headers.IfMatch.ToString());

        // Stryker disable once Boolean : which context the rest of the handler resumes on (ConfigureAwait) changes nothing a test can see.
        await settings
            .ResetAsync(key, version, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.NoContent();
    }



    /// <summary>
    /// The version an <c>If-Match</c> names.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/>: no tag, or <c>*</c>.
    /// <see cref="PreconditionErrors.Failed"/>: not one of this application's tags.
    /// </exception>
    private static long VersionOf(string ifMatch)
    {
        // Any version will do for the first check: it only tells a missing tag from one that is there.
        if (ReferenceEquals(Precondition.Check(ifMatch, 0), PreconditionErrors.Required))
        {
            throw new ErrorCodeException(PreconditionErrors.Required);
        }

        return EntityTag.TryParse(ifMatch, out var version)
            ? version
            : throw new ErrorCodeException(PreconditionErrors.Failed);
    }
}
