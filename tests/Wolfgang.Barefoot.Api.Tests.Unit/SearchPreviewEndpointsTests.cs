using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /searches/preview</c> (Barefoot#69): the route, and the handler over the real
/// <see cref="SearchPreview"/> with the stores in memory.
/// </summary>
public sealed class SearchPreviewEndpointsTests
{
    private const string Route = "/searches/preview";

    private static readonly PreviewResort Resort = new(Guid.Parse("10000000-0000-4000-8000-000000000001"), "Alpha Example Resort", ShortName: null, GatewayAirportId: null, IsOnline: true);



    [Fact]
    public async Task MapSearchPreview_when_the_api_is_built_maps_the_route_for_EditOwnSearches_with_its_problems()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app);

        Assert.Equal(SearchPreviewEndpoints.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([SearchWriteEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.EditOwnSearches)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary));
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
    public async Task PreviewAsync_when_the_definition_is_valid_answers_200_with_the_preview()
    {
        var store = new InMemorySearchPreviewStore();
        store.Hold(Resort);
        var previews = new SearchPreview(store, new InMemoryRunMonitorStore(), new InMemorySettings(), TestClock.At(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var definition = new SearchDefinition
        {
            Name = "Winter",
            Brand = Brand.Sandals,
            ResortIds = [Resort.ResortId],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 11),
        };

        var answer = await SearchPreviewEndpoints.PreviewAsync(definition, previews, CancellationToken.None);

        Assert.Equal(StatusCodes.Status200OK, answer.StatusCode);
        Assert.Equal(2, answer.Value!.RoomLookupCount);
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + Route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains("POST")
            );
    }
}
