using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /catalog/airports</c> and <c>POST /catalog/resorts</c> bring the catalog in step with a
/// snapshot, for a caller who may write catalog snapshots (Barefoot#89, #90; DESIGN §5).
/// </summary>
public sealed class CatalogSnapshotEndpointsTests
{
    private static readonly AirportSnapshotEntry Montego = new("MBJ", "Sangster", "Montego Bay", State: null, "Jamaica");

    private static readonly AirportSnapshotEntry Newark = new("EWR", "Newark Liberty", "Newark", "NJ", "United States");

    private static readonly ResortSnapshotEntry Negril = new("SNG", "Sandals Negril", Brand.Sandals, "Jamaica", "MBJ");

    private readonly InMemoryCatalogStore _store = new();

    private readonly CatalogService _catalog;



    public CatalogSnapshotEndpointsTests()
    {
        _catalog = new CatalogService(_store, TestClock.Create());
    }



    [Theory]
    [InlineData("/catalog/airports", CatalogSnapshotEndpoints.AirportsOperationId, "Brings the airports in step with a snapshot of what the booking site shows.")]
    [InlineData("/catalog/resorts", CatalogSnapshotEndpoints.ResortsOperationId, "Brings the resorts in step with a snapshot of what the booking site shows.")]
    public async Task MapCatalogSnapshots_when_the_api_is_built_maps_a_POST_that_needs_WriteCatalogSnapshots(string route, string operationId, string summary)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app, route);

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.WriteCatalogSnapshots),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Catalog"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal
        (
            [400, 401, 403, 422, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_the_snapshot_names_new_airports_adds_them_and_answers_the_counts()
    {
        var result = await CatalogSnapshotEndpoints.RefreshAirportsAsync(new AirportSnapshot([Montego, Newark]), _catalog, CancellationToken.None);

        Assert.Equal((2, 0, 0), (result.Value!.AddedCount, result.Value.UpdatedCount, result.Value.DeactivatedCount));
        Assert.Empty(result.Value.Warnings);
        Assert.Single(_store.AirportRefreshes);
    }



    [Fact]
    public async Task RefreshResortsAsync_when_the_snapshot_names_a_new_resort_adds_it_and_answers_the_counts()
    {
        _store.Hold(Montego);

        var result = await CatalogSnapshotEndpoints.RefreshResortsAsync(new ResortSnapshot([Negril]), _catalog, CancellationToken.None);

        Assert.Equal(1, result.Value!.AddedCount);
        Assert.Single(_store.ResortRefreshes);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_the_snapshot_names_nothing_is_refused_and_so_is_RefreshResortsAsync()
    {
        var airports = await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshAirportsAsync(new AirportSnapshot([]), _catalog, CancellationToken.None));
        var resorts = await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshResortsAsync(new ResortSnapshot([]), _catalog, CancellationToken.None));

        Assert.Same(CatalogErrors.SnapshotRefused, airports.Code);
        Assert.Same(CatalogErrors.SnapshotRefused, resorts.Code);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_the_body_is_missing_or_has_no_list_is_refused_as_malformed_and_so_is_RefreshResortsAsync()
    {
        var refusals = new[]
        {
            await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshAirportsAsync(null, _catalog, CancellationToken.None)),
            await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshAirportsAsync(new AirportSnapshot(null!), _catalog, CancellationToken.None)),
            await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshResortsAsync(null, _catalog, CancellationToken.None)),
            await Assert.ThrowsAsync<ErrorCodeException>(() => CatalogSnapshotEndpoints.RefreshResortsAsync(new ResortSnapshot(null!), _catalog, CancellationToken.None)),
        };

        Assert.All(refusals, refusal => Assert.Same(GeneralErrors.Malformed, refusal.Code));
        Assert.Empty(_store.AirportRefreshes);
        Assert.Empty(_store.ResortRefreshes);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_given_no_catalog_throws_and_so_does_RefreshResortsAsync()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("catalog", () => CatalogSnapshotEndpoints.RefreshAirportsAsync(new AirportSnapshot([Montego]), null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("catalog", () => CatalogSnapshotEndpoints.RefreshResortsAsync(new ResortSnapshot([Negril]), null!, CancellationToken.None));
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app, string route)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));
    }
}
