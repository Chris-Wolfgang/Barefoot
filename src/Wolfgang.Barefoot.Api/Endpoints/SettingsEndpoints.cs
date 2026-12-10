using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// <c>/settings</c>: the settings registry as an Admin reads it (ADR 0011 §2), through
/// <see cref="ISettingService"/>.
/// </summary>
internal static class SettingsEndpoints
{
    internal const string ListOperationId = "listSettings";

    internal const string GetOperationId = "getSetting";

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
}
