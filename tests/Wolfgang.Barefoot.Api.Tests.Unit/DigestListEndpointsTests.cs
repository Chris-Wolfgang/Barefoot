using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Tests.Unit.Readiness;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class DigestListEndpointsTests
{
    private static readonly Guid Owner = Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100");

    private static readonly Guid Stranger = Guid.Parse("10111213-1415-1617-1819-1a1b1c1d1e1f");

    private static readonly Guid OwnersDigest = Guid.Parse("20212223-2425-2627-2829-2a2b2c2d2e2f");

    private static readonly Guid StrangersDigest = Guid.Parse("21212223-2425-2627-2829-2a2b2c2d2e2f");

    private static readonly Guid StrangersOtherDigest = Guid.Parse("01212223-2425-2627-2829-2a2b2c2d2e2f");



    [Theory]
    [InlineData("/digests/mine", DigestListEndpoints.ListMineOperationId, "own.read")]
    [InlineData("/digests", DigestListEndpoints.ListOperationId, "users.manage_data")]
    public async Task MapDigestLists_when_the_api_is_built_maps_each_list_with_its_permission(string route, string operationId, string permission)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));
        var produces = endpoint
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>();

        Assert.Equal(["GET"], endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
        Assert.Equal("permission:" + permission, Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy);
        Assert.Equal(operationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal(["Digests"], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
        Assert.Equal
        (
            [StatusCodes.Status200OK, StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized, StatusCodes.Status403Forbidden, StatusCodes.Status503ServiceUnavailable],
            produces
                .Select(answer => answer.StatusCode)
                .Order()
        );
        Assert.Equal(typeof(Page<DigestDeliveryResponse>), produces.Single(answer => answer.StatusCode == StatusCodes.Status200OK).Type);
        Assert.All
        (
            produces.Where(answer => answer.StatusCode != StatusCodes.Status200OK),
            answer =>
            {
                Assert.Equal(typeof(ProblemResponse), answer.Type);
                Assert.Equal([ProblemWriter.ContentType], answer.ContentTypes);
            }
        );
    }



    [Fact]
    public async Task ListMineAsync_when_the_caller_is_an_Admin_returns_their_own_digests_only()
    {
        var list = ListOf(new TestCaller { PersonId = Owner, Roles = [AppRoles.Admin] });

        var result = await DigestListEndpoints.ListMineAsync(new DigestListQuery(), list, CancellationToken.None);

        Assert.Equal([OwnersDigest], result.Value!.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListAsync_when_the_caller_is_an_Admin_returns_every_owners_digests_newest_first()
    {
        var list = ListOf(new TestCaller { PersonId = Owner, Roles = [AppRoles.Admin] });

        var result = await DigestListEndpoints.ListAsync(new DigestListQuery(), list, CancellationToken.None);

        Assert.Equal([StrangersDigest, StrangersOtherDigest, OwnersDigest], result.Value!.Items.Select(item => item.Id));
        Assert.Equal(3, result.Value.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_the_filter_and_page_are_given_passes_them_on()
    {
        var list = ListOf(new TestCaller { PersonId = Owner, Roles = [AppRoles.Admin] });

        var result = await DigestListEndpoints.ListAsync(new DigestListQuery(SearchId: Stranger, Size: 1), list, CancellationToken.None);

        Assert.Equal([StrangersDigest], result.Value!.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListMineAsync_when_the_page_is_malformed_refuses_with_page_malformed()
    {
        var list = ListOf(new TestCaller { PersonId = Owner, Roles = [AppRoles.Editor] });

        var refusal = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => DigestListEndpoints.ListMineAsync(new DigestListQuery(Sort: "subject"), list, CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refusal.Code);
    }



    [Fact]
    public async Task ListAsync_when_called_over_http_reads_the_filter_and_the_page_from_the_query_string()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        var query = "?searchId=" + Stranger + "&from=1970-01-02&to=1970-01-02&text=JAMAICA&undeliveredOnly=true&sort=-created&size=1";

        var httpContext = await CallAsync(app, "/digests", query);
        httpContext.Response.Body.Position = 0;
        var page = await JsonSerializer.DeserializeAsync(httpContext.Response.Body, ContractsJson.Default.PageDigestDeliveryResponse);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal([StrangersDigest], page!.Items.Select(item => item.Id));
        Assert.Equal(1, page.TotalCount);
        Assert.Equal(DeliveryStatus.Pending, page.Items[0].Status);
    }



    [Theory]
    [InlineData("/digests/mine", "?size=many")]
    [InlineData("/digests", "?from=yesterday")]
    public async Task ListAsync_when_a_query_value_cannot_be_read_answers_400(string route, string query)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var httpContext = await CallAsync(app, route, query);

        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
    }



    [Fact]
    public void DigestListQuery_when_given_every_member_gives_the_filter_and_the_page()
    {
        var day = new DateOnly(2026, 11, 4);
        var query = new DigestListQuery(Stranger, day, day.AddDays(1), "Jamaica", UndeliveredOnly: true, "next", "previous", "created", 10);

        Assert.Equal(new DigestFilter(Stranger, day, day.AddDays(1), "Jamaica", UndeliveredOnly: true), query.Filter);
        Assert.Equal(new PageRequest("next", "previous", "created", 10), query.Page);
    }



    [Fact]
    public void DigestListQuery_when_nothing_is_given_narrows_nothing_and_asks_for_the_first_page()
    {
        var query = new DigestListQuery();

        Assert.Equal(new DigestFilter(), query.Filter);
        Assert.Equal(new PageRequest(), query.Page);
    }



    /// <summary>
    /// Runs the request delegate of one mapped list as the API built it, with a query string, over an
    /// in-memory store and an Admin caller, with the database ready so the readiness gate lets it
    /// through. Nothing routes or authorizes: the delegate is the part that reads the query string and
    /// writes the answer.
    /// </summary>
    private static async Task<DefaultHttpContext> CallAsync(WebApplication app, string route, string query)
    {
        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current)))
            .AddSingleton(ListOf(new TestCaller { PersonId = Owner, Roles = [AppRoles.Admin] }))
            .ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ContractsJson.Default))
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = ApiHost.RoutePrefix + route;
        httpContext.Request.QueryString = new QueryString(query);
        httpContext.Response.Body = new MemoryStream();

        await endpoint.RequestDelegate!(httpContext);

        return httpContext;
    }



    private static DigestList ListOf(ICaller caller)
    {
        var store = new InMemoryDeliveryStore();
        store.Hold(Guid.NewGuid(), Delivery(OwnersDigest, Owner), Owner, DateTimeOffset.UnixEpoch);
        store.Hold(Guid.NewGuid(), Delivery(StrangersDigest, Stranger), Stranger, DateTimeOffset.UnixEpoch.AddDays(1));
        store.Hold(Guid.NewGuid(), Delivery(StrangersOtherDigest, Stranger) with { Subject = "Antigua in May" }, Stranger, DateTimeOffset.UnixEpoch.AddDays(1));

        return new DigestList(store, caller);
    }



    private static PendingDelivery Delivery(Guid id, Guid searchId)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = searchId,
            Address = "owner@example.com",
            Subject = "Jamaica in March",
            HtmlBody = "<p>Three rooms</p>",
            TextBody = "Three rooms",
        };
    }
}
