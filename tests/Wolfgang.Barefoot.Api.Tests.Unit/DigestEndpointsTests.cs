using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class DigestEndpointsTests
{
    private static readonly Guid Owner = Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100");

    private static readonly Guid Stranger = Guid.Parse("10111213-1415-1617-1819-1a1b1c1d1e1f");

    private static readonly PendingDelivery Digest = new()
    {
        Id = Guid.Parse("20212223-2425-2627-2829-2a2b2c2d2e2f"),
        SearchId = Guid.Parse("30313233-3435-3637-3839-3a3b3c3d3e3f"),
        Address = "owner@example.com",
        Subject = "Jamaica in March",
        HtmlBody = "<p>Three rooms</p>",
        TextBody = "Three rooms",
    };



    [Fact]
    public async Task MapDigests_when_the_api_is_built_maps_the_read_of_one_digest_for_those_who_read_their_own()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/digests/{id:guid}", StringComparison.Ordinal));

        Assert.Equal(["GET"], endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
        Assert.Equal(PermissionPolicies.NameOf(Permissions.ReadOwn), Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
        Assert.Equal(DigestEndpoints.GetOperationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal(["Digests"], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
        Assert.Equal
        (
            [StatusCodes.Status200OK, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status404NotFound, StatusCodes.Status503ServiceUnavailable],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Select(produces => produces.StatusCode)
                .Order()
        );
        Assert.All
        (
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.StatusCode != StatusCodes.Status200OK),
            produces =>
            {
                Assert.Equal(typeof(ProblemResponse), produces.Type);
                Assert.Equal([ProblemWriter.ContentType], produces.ContentTypes);
            }
        );
    }



    [Fact]
    public async Task GetAsync_when_the_caller_owns_the_search_returns_the_stored_digest()
    {
        var caller = new TestCaller { PersonId = Owner, Roles = [AppRoles.Editor] };

        var result = await DigestEndpoints.GetAsync(Digest.Id, ContentOf(Owner), caller, CancellationToken.None);

        Assert.Equal
        (
            new DigestContentResponse(Digest.Id, Digest.Subject, Digest.HtmlBody, Digest.TextBody),
            result.Value
        );
    }



    [Fact]
    public async Task GetAsync_when_the_digest_is_another_users_refuses_with_not_found()
    {
        var caller = new TestCaller { PersonId = Stranger, Roles = [AppRoles.Editor] };

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => DigestEndpoints.GetAsync(Digest.Id, ContentOf(Owner), caller, CancellationToken.None)
        );

        Assert.Equal(DigestErrors.NotFound, refusal.Code);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_is_an_Admin_returns_another_users_digest()
    {
        var caller = new TestCaller { PersonId = Stranger, Roles = [AppRoles.Admin] };

        var result = await DigestEndpoints.GetAsync(Digest.Id, ContentOf(Owner), caller, CancellationToken.None);

        Assert.Equal(Digest.Id, result.Value!.Id);
    }



    [Fact]
    public async Task GetAsync_when_nobody_is_signed_in_refuses_with_not_found()
    {
        var caller = new TestCaller { PersonId = null, Roles = [AppRoles.Editor] };

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => DigestEndpoints.GetAsync(Digest.Id, ContentOf(Owner), caller, CancellationToken.None)
        );

        Assert.Equal(DigestErrors.NotFound, refusal.Code);
    }



    private static DigestContent ContentOf(Guid owner)
    {
        var store = new InMemoryDeliveryStore();
        store.Hold(Guid.NewGuid(), Digest, owner, DateTimeOffset.UnixEpoch);

        return new DigestContent(store);
    }
}
