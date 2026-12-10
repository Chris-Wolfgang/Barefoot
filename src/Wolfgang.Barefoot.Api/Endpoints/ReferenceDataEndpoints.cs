using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Access;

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

    /// <summary>The name of the operation that lists the room vocabulary values.</summary>
    internal const string VocabularyOperationId = "listVocabulary";

    /// <summary>The tag the operations are grouped under in the OpenAPI document.</summary>
    internal const string Tag = "Reference data";



    /// <summary>
    /// Maps <c>GET /catalog/status</c>, <c>GET /airports</c>, <c>GET /resorts</c> and <c>GET /vocabulary</c>.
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
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/airports", ListAirportsAsync)
            .WithName(AirportsOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/resorts", ListResortsAsync)
            .WithName(ResortsOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ReadOwn);

        routes
            .MapGet("/vocabulary", ListVocabularyAsync)
            .WithName(VocabularyOperationId)
            .WithTags(Tag)
            .RequirePermission(Permissions.ReadOwn);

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
    /// One page of the airports whose code or name contains <paramref name="find"/>.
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
    /// The room vocabulary values of one <paramref name="kind"/>, or of all four, stale ones included, each with its age.
    /// </summary>
    internal static Task<IReadOnlyList<VocabularyValueResponse>> ListVocabularyAsync
    (
        VocabularyAges vocabulary,
        VocabularyKind? kind,
        CancellationToken cancellationToken
    )
    {
        return vocabulary.ListAsync(kind, cancellationToken);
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
