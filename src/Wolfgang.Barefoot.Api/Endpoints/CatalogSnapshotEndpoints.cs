using Microsoft.AspNetCore.Http.HttpResults;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// How the scraper keeps the catalog in step with the booking site (DESIGN §5; ADR 0017):
/// <c>POST /catalog/airports</c> and <c>POST /catalog/resorts</c> each take a snapshot of what the
/// site shows, apply the differences and answer the counts and warnings. A snapshot the safety rule
/// refuses changes nothing and is <c>422</c>.
/// </summary>
internal static class CatalogSnapshotEndpoints
{
    /// <summary>The name of the airport snapshot operation in the OpenAPI document.</summary>
    internal const string AirportsOperationId = "refreshAirports";

    /// <summary>The name of the resort snapshot operation in the OpenAPI document.</summary>
    internal const string ResortsOperationId = "refreshResorts";

    private const string Tag = "Catalog";



    /// <summary>
    /// Maps <c>POST /catalog/airports</c> and <c>POST /catalog/resorts</c>, each for callers who may
    /// write catalog snapshots.
    /// </summary>
    /// <param name="routes">The routes under the version prefix.</param>
    public static IEndpointRouteBuilder MapCatalogSnapshots(this IEndpointRouteBuilder routes)
    {
        routes
            .MapPost
            (
                "/catalog/airports",
                // A lambda, not the method group: the OpenAPI document would take its words from the
                // method's XML comment, which is written for this code's readers.
                (AirportSnapshot snapshot, ICatalogService catalog, CancellationToken cancellationToken) =>
                    RefreshAirportsAsync(snapshot, catalog, cancellationToken)
            )
            .WithName(AirportsOperationId)
            .WithTags(Tag)
            .WithSummary("Brings the airports in step with a snapshot of what the booking site shows.")
            .ProducesSnapshotProblems();

        routes
            .MapPost
            (
                "/catalog/resorts",
                (ResortSnapshot snapshot, ICatalogService catalog, CancellationToken cancellationToken) =>
                    RefreshResortsAsync(snapshot, catalog, cancellationToken)
            )
            .WithName(ResortsOperationId)
            .WithTags(Tag)
            .WithSummary("Brings the resorts in step with a snapshot of what the booking site shows.")
            .ProducesSnapshotProblems();

        return routes;
    }



    /// <summary>
    /// Applies an airport snapshot and answers what changed.
    /// </summary>
    /// <param name="snapshot">What the site shows.</param>
    /// <param name="catalog">Keeps the catalog in step.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: no snapshot is given.
    /// <see cref="CatalogErrors.SnapshotRefused"/>: from <see cref="ICatalogService"/>.
    /// </exception>
    internal static async Task<Ok<CatalogRefreshResponse>> RefreshAirportsAsync
    (
        AirportSnapshot? snapshot,
        ICatalogService catalog,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (snapshot?.Airports is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var refreshed = await catalog
            .RefreshAirportsAsync(snapshot, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(refreshed);
    }



    /// <summary>
    /// Applies a resort snapshot and answers what changed.
    /// </summary>
    /// <param name="snapshot">What the site shows.</param>
    /// <param name="catalog">Keeps the catalog in step.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.Malformed"/>: no snapshot is given.
    /// <see cref="CatalogErrors.SnapshotRefused"/>: from <see cref="ICatalogService"/>.
    /// </exception>
    internal static async Task<Ok<CatalogRefreshResponse>> RefreshResortsAsync
    (
        ResortSnapshot? snapshot,
        ICatalogService catalog,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);

        if (snapshot?.Resorts is null)
        {
            throw new ErrorCodeException(GeneralErrors.Malformed);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var refreshed = await catalog
            .RefreshResortsAsync(snapshot, cancellationToken)
            .ConfigureAwait(false);

        return TypedResults.Ok(refreshed);
    }



    private static RouteHandlerBuilder ProducesSnapshotProblems(this RouteHandlerBuilder route)
    {
        return route
            .ProducesProblems
            (
                StatusCodes.Status400BadRequest,
                StatusCodes.Status401Unauthorized,
                StatusCodes.Status403Forbidden,
                StatusCodes.Status422UnprocessableEntity
            )
            .RequirePermission(Permissions.WriteCatalogSnapshots);
    }
}
