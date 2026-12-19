using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>PUT /airports/{id}/time-zone</c>: an Admin sets an airport's time zone at the version
/// <c>If-Match</c> names (Barefoot#92).
/// </summary>
public sealed class ReferenceDataAirportZoneEndpointTests
{
    private static readonly Guid Field = Guid.Parse("10000000-0000-4000-8000-000000000005");

    private static readonly DateTimeOffset Now = new(2026, 12, 12, 9, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task MapReferenceData_when_the_api_is_built_maps_a_PUT_of_the_zone_that_needs_ManageReferenceData()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/airports/{id:guid}/time-zone", StringComparison.Ordinal));

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ManageReferenceData), endpoint.Metadata.GetRequiredMetadata<IAuthorizeData>().Policy);
        Assert.Equal(ReferenceDataEndpoints.SetAirportTimeZoneOperationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal([ReferenceDataEndpoints.Tag], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
        Assert.Equal(["PUT"], endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
    }



    [Fact]
    public async Task SetAirportTimeZoneAsync_when_the_version_matches_answers_the_airport_with_its_new_tag()
    {
        var httpContext = new DefaultHttpContext();

        var answered = await ReferenceDataEndpoints.SetAirportTimeZoneAsync(Field, "\"3\"", new SetAirportTimeZoneRequest("America/St_Vincent"), Zones(), httpContext, CancellationToken.None);

        Assert.Equal(("America/St_Vincent", 4L), (answered.Value!.TimeZoneId, answered.Value.Version));
        Assert.Equal(EntityTag.Of(4), httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task SetAirportTimeZoneAsync_when_no_If_Match_is_sent_requires_one()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => ReferenceDataEndpoints.SetAirportTimeZoneAsync(Field, ifMatch: null, new SetAirportTimeZoneRequest("America/St_Vincent"), Zones(), new DefaultHttpContext(), CancellationToken.None));

        Assert.Same(PreconditionErrors.Required, refused.Code);
    }



    [Fact]
    public async Task SetAirportTimeZoneAsync_when_no_body_is_sent_is_malformed()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => ReferenceDataEndpoints.SetAirportTimeZoneAsync(Field, "\"3\"", request: null, Zones(), new DefaultHttpContext(), CancellationToken.None));

        Assert.Same(GeneralErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task SetAirportTimeZoneAsync_when_a_part_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("zones", () => ReferenceDataEndpoints.SetAirportTimeZoneAsync(Field, "\"3\"", new SetAirportTimeZoneRequest("America/St_Vincent"), null!, new DefaultHttpContext(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("httpContext", () => ReferenceDataEndpoints.SetAirportTimeZoneAsync(Field, "\"3\"", new SetAirportTimeZoneRequest("America/St_Vincent"), Zones(), null!, CancellationToken.None));
    }



    private static AirportZones Zones()
    {
        var store = new InMemoryReferenceDataStore();
        store.Hold(new AirportResponse(Field, "GGG", "Example International", "Example City", TimeZoneId: null, IsDeparture: true, IsGateway: false, Now, SearchCount: 2, Version: 3));

        return new AirportZones(store, new InMemoryIssueStore(), TestClock.At(Now));
    }
}
