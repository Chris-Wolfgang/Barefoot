using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// The contract lists every status an operation answers (API-CONVENTIONS), so an operation that only
/// a caller with a permission may reach lists the <c>401</c> it answers without a token and the
/// <c>403</c> it answers without the permission (Barefoot#978).
/// </summary>
public sealed class AuthorizationStatusesTests
{
    [Fact]
    public async Task Endpoints_when_they_require_authorization_list_401_and_403()
    {
        await using var factory = new WebApplicationFactory<Program>();

        var gated = factory
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where
            (
                endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0
                    && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null
            )
            .ToList();

        Assert.All
        (
            gated,
            endpoint => Assert.True
            (
                Lists(endpoint, StatusCodes.Status401Unauthorized) && Lists(endpoint, StatusCodes.Status403Forbidden),
                $"{string.Join(',', endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods)} {endpoint.RoutePattern.RawText} does not list both 401 and 403"
            )
        );
    }



    [Fact]
    public async Task Endpoints_when_listed_include_some_that_require_authorization()
    {
        await using var factory = new WebApplicationFactory<Program>();

        var gated = factory
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Count(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0);

        Assert.True(gated > 0, "no endpoint requires authorization, so the test above checks nothing");
    }



    private static bool Lists(RouteEndpoint endpoint, int status)
    {
        return endpoint
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Any(produces => produces.StatusCode == status);
    }
}
