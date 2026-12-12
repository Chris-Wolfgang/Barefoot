using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>PUT /resorts/{id}</c>: an Admin sets a resort's short name and drive time at the version
/// <c>If-Match</c> names (Barefoot#91).
/// </summary>
public sealed class ReferenceDataResortUpdateEndpointTests
{
    private static readonly Guid Bay = Guid.Parse("10000000-0000-4000-8000-000000000001");



    [Fact]
    public async Task MapReferenceData_when_the_api_is_built_maps_a_PUT_that_needs_ManageReferenceData()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/resorts/{id:guid}", StringComparison.Ordinal));

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ManageReferenceData), endpoint.Metadata.GetRequiredMetadata<IAuthorizeData>().Policy);
        Assert.Equal(ReferenceDataEndpoints.UpdateResortOperationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal([ReferenceDataEndpoints.Tag], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
        Assert.Equal(["PUT"], endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
    }



    [Fact]
    public async Task UpdateResortAsync_when_the_version_matches_answers_the_resort_with_its_new_tag()
    {
        var httpContext = new DefaultHttpContext();

        var answered = await ReferenceDataEndpoints.UpdateResortAsync(Bay, "\"3\"", new UpdateResortRequest("Bay", 25), Data(), httpContext, CancellationToken.None);

        Assert.Equal(("Bay", 25, 4L), (answered.Value!.ShortName, answered.Value.DriveMinutes, answered.Value.Version));
        Assert.Equal(EntityTag.Of(4), httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task UpdateResortAsync_when_no_If_Match_is_sent_requires_one()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => ReferenceDataEndpoints.UpdateResortAsync(Bay, ifMatch: null, new UpdateResortRequest("Bay", 25), Data(), new DefaultHttpContext(), CancellationToken.None));

        Assert.Same(PreconditionErrors.Required, refused.Code);
    }



    [Fact]
    public async Task UpdateResortAsync_when_no_body_is_sent_is_malformed()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => ReferenceDataEndpoints.UpdateResortAsync(Bay, "\"3\"", request: null, Data(), new DefaultHttpContext(), CancellationToken.None));

        Assert.Same(GeneralErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task UpdateResortAsync_when_a_part_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("referenceData", () => ReferenceDataEndpoints.UpdateResortAsync(Bay, "\"3\"", new UpdateResortRequest("Bay", 25), null!, new DefaultHttpContext(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("httpContext", () => ReferenceDataEndpoints.UpdateResortAsync(Bay, "\"3\"", new UpdateResortRequest("Bay", 25), Data(), null!, CancellationToken.None));
    }



    private static ReferenceData Data()
    {
        var store = new InMemoryReferenceDataStore();
        store.Hold
        (
            new ResortResponse
            (
                Bay,
                "RES1",
                "Example Bay Resort",
                ShortName: null,
                Brand.Sandals,
                "North Island",
                GatewayAirportCode: "GGG",
                DriveMinutes: null,
                OfflineSince: null,
                new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero),
                SearchCount: 2,
                Version: 3
            )
        );

        return new ReferenceData(store);
    }
}
