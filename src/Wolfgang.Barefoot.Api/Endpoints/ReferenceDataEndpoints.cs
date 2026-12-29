using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// Reading the reference data (DESIGN §7; Barefoot#94): when it was last refreshed, the airports
/// and the resorts a page at a time, and the room vocabularies, for the search editor's pickers and
/// the Admin's Reference data page. Nothing here refreshes anything: that is the scraper's job.
/// </summary>
internal static class ReferenceDataEndpoints
{
    /// <summary>The name of the operation that says when the reference data was last refreshed.</summary>
    internal const string StatusOperationId = "getCatalogStatus";

    /// <summary>The name of the operation that lists the airports.</summary>
    internal const string AirportsOperationId = "listAirports";

    /// <summary>The name of the operation that lists the resorts.</summary>
    internal const string ResortsOperationId = "listResorts";

    /// <summary>The name of the operation that sets a resort's short name and drive time.</summary>
    internal const string UpdateResortOperationId = "updateResort";

    /// <summary>The name of the operation that sets an airport's time zone.</summary>
    internal const string SetAirportTimeZoneOperationId = "setAirportTimeZone";

    /// <summary>The name of the operation that lists the room vocabulary values.</summary>
    internal const string VocabularyOperationId = "listVocabulary";

    /// <summary>The tag the operations are grouped under in the OpenAPI document.</summary>
    internal const string Tag = "Reference data";



    /// <summary>
    /// Maps <c>GET /catalog/status</c>, <c>GET /airports</c>, <c>GET /resorts</c>, <c>GET /vocabulary</c>
    /// and the Admin's changes (<see cref="MapReferenceDataChanges"/>).
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapReferenceData(this IEndpointRouteBuilder routes)
    {
        // ReadOwn: every signed-in person picks resorts and airports in the search editor. How many
        // searches use each is told only to a caller who may change the reference data.
        routes
            .MapGet("/catalog/status", GetStatusAsync)
            .WithName(StatusOperationId)
            .WithTags(Tag)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/airports", ListAirportsAsync)
            .WithName(AirportsOperationId)
            .WithTags(Tag)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/resorts", ListResortsAsync)
            .WithName(ResortsOperationId)
            .WithTags(Tag)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/vocabulary", ListVocabularyAsync)
            .WithName(VocabularyOperationId)
            .WithTags(Tag)
            .ProducesProblems(StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden)
            .RequirePermission(Permissions.ReadOwn);

        return routes.MapReferenceDataChanges();
    }



    /// <summary>
    /// Maps the Admin's changes to the reference data: <c>PUT /resorts/{id}</c>, then
    /// <see cref="MapAirportZoneChange"/>; each at the version <c>If-Match</c> names.
    /// </summary>
    private static IEndpointRouteBuilder MapReferenceDataChanges(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPut
            (
                "/resorts/{id:guid}",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (
                    Guid id,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    UpdateResortRequest request,
                    ReferenceData referenceData,
                    HttpContext httpContext,
                    CancellationToken cancellationToken
                ) => UpdateResortAsync(id, ifMatch, request, referenceData, httpContext, cancellationToken)
            )
            .WithName(UpdateResortOperationId)
            .WithTags(Tag)
            .WithSummary("Sets a resort's short name and drive time, at the version If-Match names; the site's own facts are read-only.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status422UnprocessableEntity,
                StatusCodes.Status428PreconditionRequired
            )
            .RequirePermission(Permissions.ManageReferenceData);

        return routes.MapAirportZoneChange();
    }



    /// <summary>
    /// Maps <c>PUT /airports/{id}/time-zone</c>, which sets an airport's time zone at the version
    /// <c>If-Match</c> names.
    /// </summary>
    private static IEndpointRouteBuilder MapAirportZoneChange(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPut
            (
                "/airports/{id:guid}/time-zone",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (
                    Guid id,
                    [FromHeader(Name = "If-Match")] string? ifMatch,
                    SetAirportTimeZoneRequest request,
                    // Named as a service, so a host that never registers it can still map the route.
                    [FromServices] AirportZones zones,
                    HttpContext httpContext,
                    CancellationToken cancellationToken
                ) => SetAirportTimeZoneAsync(id, ifMatch, request, zones, httpContext, cancellationToken)
            )
            .WithName(SetAirportTimeZoneOperationId)
            .WithTags(Tag)
            .WithSummary("Sets an airport's IANA time zone, at the version If-Match names; resolves the Open issue that said it had none.")
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status404NotFound,
                StatusCodes.Status412PreconditionFailed,
                StatusCodes.Status422UnprocessableEntity,
                StatusCodes.Status428PreconditionRequired
            )
            .RequirePermission(Permissions.ManageReferenceData);

        return routes;
    }



    /// <summary>
    /// When the reference data was last refreshed from the booking site.
    /// </summary>
    internal static Task<CatalogStatusResponse> GetStatusAsync
    (
        ReferenceData referenceData,
        CancellationToken cancellationToken
    )
    {
        return referenceData.GetStatusAsync(cancellationToken);
    }



    /// <summary>
    /// One page of the airports whose code, name or city contains <paramref name="find"/>.
    /// </summary>
    internal static Task<Page<AirportResponse>> ListAirportsAsync
    (
        ReferenceData referenceData,
        ICaller caller,
        string? find,
        string? after,
        string? before,
        string? sort,
        int? size,
        CancellationToken cancellationToken
    )
    {
        return referenceData
            .ListAirportsAsync
            (
                find,
                new PageRequest(after, before, sort, size),
                SeesSearchCounts(caller),
                cancellationToken
            );
    }



    /// <summary>
    /// One page of the resorts, offline ones included, whose code, name, short name or island contains <paramref name="find"/>.
    /// </summary>
    internal static Task<Page<ResortResponse>> ListResortsAsync
    (
        ReferenceData referenceData,
        ICaller caller,
        string? find,
        string? after,
        string? before,
        string? sort,
        int? size,
        CancellationToken cancellationToken
    )
    {
        return referenceData
            .ListResortsAsync
            (
                find,
                new PageRequest(after, before, sort, size),
                SeesSearchCounts(caller),
                cancellationToken
            );
    }



    /// <summary>
    /// Sets a resort's short name and drive time, at the version <c>If-Match</c> names, and answers
    /// the resort with its new tag.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>
    /// (<see cref="IfMatch.VersionOf"/>); <see cref="GeneralErrors.Malformed"/>: no body; otherwise
    /// what <see cref="ReferenceData.UpdateResortAsync"/> refuses.
    /// </exception>
    internal static async Task<Ok<ResortResponse>> UpdateResortAsync
    (
        Guid id,
        string? ifMatch,
        UpdateResortRequest? request,
        ReferenceData referenceData,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(referenceData);
        ArgumentNullException.ThrowIfNull(httpContext);

        var version = IfMatch.VersionOf(ifMatch);

        if (request is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var updated = await referenceData
            .UpdateResortAsync(id, version, request, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(updated.Version);

        return TypedResults.Ok(updated);
    }



    /// <summary>
    /// Sets an airport's time zone, at the version <c>If-Match</c> names, and answers the airport
    /// with its new tag.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>
    /// (<see cref="IfMatch.VersionOf"/>); <see cref="GeneralErrors.Malformed"/>: no body; otherwise
    /// what <see cref="AirportZones.SetAsync"/> refuses.
    /// </exception>
    internal static async Task<Ok<AirportResponse>> SetAirportTimeZoneAsync
    (
        Guid id,
        string? ifMatch,
        SetAirportTimeZoneRequest? request,
        AirportZones zones,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(httpContext);

        var version = IfMatch.VersionOf(ifMatch);

        if (request is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var updated = await zones
            .SetAsync(id, version, request, cancellationToken)
            .ConfigureAwait(false);

        httpContext.Response.Headers.ETag = EntityTag.Of(updated.Version);

        return TypedResults.Ok(updated);
    }



    /// <summary>
    /// One page of the room vocabulary values of one <paramref name="kind"/>, or of all four, stale ones included, each with its age, whose text contains <paramref name="find"/>.
    /// </summary>
    internal static Task<Page<VocabularyValueResponse>> ListVocabularyAsync
    (
        VocabularyAges vocabulary,
        VocabularyKind? kind,
        string? find,
        string? after,
        string? before,
        string? sort,
        int? size,
        CancellationToken cancellationToken
    )
    {
        return vocabulary.ListAsync
        (
            kind,
            find,
            new PageRequest(after, before, sort, size),
            cancellationToken
        );
    }



    /// <summary>
    /// Whether the caller is told how many searches use each row: only one who may change the
    /// reference data, so nobody else learns what other people search for.
    /// </summary>
    internal static bool SeesSearchCounts(ICaller caller)
    {
        return RolePermissions.Grants(caller.Roles, Permissions.ManageReferenceData);
    }
}
