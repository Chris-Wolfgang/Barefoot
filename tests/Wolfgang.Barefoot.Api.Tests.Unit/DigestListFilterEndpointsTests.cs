using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Tests.Unit.Readiness;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The Admin's Deliveries page narrows <c>GET /digests</c> by status, run, owner and address
/// (DESIGN §12, Deliveries; Barefoot#119).
/// </summary>
public sealed class DigestListFilterEndpointsTests
{
    private static readonly Guid Admin = Guid.Parse("0f0e0d0c-0b0a-0908-0706-050403020100");

    private static readonly Guid Lee = Guid.Parse("10111213-1415-1617-1819-1a1b1c1d1e1f");

    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly Guid Wanted = Guid.Parse("20212223-2425-2627-2829-2a2b2c2d2e2f");



    [Fact]
    public void DigestListQuery_when_given_the_status_run_owner_and_address_puts_them_in_the_filter()
    {
        var query = new DigestListQuery(Status: DeliveryStatus.Failed, RunId: RunId, OwnerId: Lee, Address: "lee@example.com");

        Assert.Equal
        (
            new DigestFilter(Status: DeliveryStatus.Failed, RunId: RunId, OwnerId: Lee, Address: "lee@example.com"),
            query.Filter
        );
    }



    [Fact]
    public async Task ListAsync_when_called_over_http_reads_the_status_run_owner_and_address_from_the_query_string()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        var query = "?status=Failed&runId=" + RunId + "&ownerId=" + Lee + "&address=LEE@example.com";

        var httpContext = await CallAsync(app, query);
        httpContext.Response.Body.Position = 0;
        var page = await JsonSerializer.DeserializeAsync(httpContext.Response.Body, ContractsJson.Default.PageDigestDeliveryResponse);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal([Wanted], page!.Items.Select(item => item.Id));
    }



    [Fact]
    public async Task ListAsync_when_the_status_is_not_one_answers_400()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var httpContext = await CallAsync(app, "?status=Lost");

        Assert.Equal(StatusCodes.Status400BadRequest, httpContext.Response.StatusCode);
    }



    /// <summary>
    /// Runs the request delegate of <c>GET /digests</c> as the API built it, over an in-memory store
    /// and an Admin caller, with the database ready.
    /// </summary>
    private static async Task<DefaultHttpContext> CallAsync(WebApplication app, string query)
    {
        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/digests", StringComparison.Ordinal));
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton(await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current)))
            .AddSingleton(await ListAsync())
            .ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ContractsJson.Default))
            .BuildServiceProvider();
        var httpContext = new DefaultHttpContext { RequestServices = services };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = ApiHost.RoutePrefix + "/digests";
        httpContext.Request.QueryString = new QueryString(query);
        httpContext.Response.Body = new MemoryStream();

        await endpoint.RequestDelegate!(httpContext);

        return httpContext;
    }



    /// <summary>
    /// Five digests, of which only <see cref="Wanted"/> is Lee's, of the run, to Lee's address and
    /// failed; each other one differs in one of those.
    /// </summary>
    private static async Task<DigestList> ListAsync()
    {
        var store = new InMemoryDeliveryStore();
        var digests = new[]
        {
            (Id: Guid.NewGuid(), Run: RunId, Owner: Lee, Address: "lee@example.com", Failed: false),
            (Id: Guid.NewGuid(), Run: Guid.NewGuid(), Owner: Lee, Address: "lee@example.com", Failed: true),
            (Id: Guid.NewGuid(), Run: RunId, Owner: Admin, Address: "lee@example.com", Failed: true),
            (Id: Guid.NewGuid(), Run: RunId, Owner: Lee, Address: "sam@example.com", Failed: true),
            (Id: Wanted, Run: RunId, Owner: Lee, Address: "lee@example.com", Failed: true),
        };

        foreach (var digest in digests)
        {
            store.Hold(digest.Run, Delivery(digest.Id, digest.Address), digest.Owner, DateTimeOffset.UnixEpoch);

            if (digest.Failed)
            {
                await store.RecordFailedAsync(digest.Id, "The mailbox is full.", CancellationToken.None);
            }
        }

        return new DigestList(store, new TestCaller { PersonId = Admin, Roles = [AppRoles.Admin] });
    }



    private static PendingDelivery Delivery(Guid id, string address)
    {
        return new PendingDelivery
        {
            Id = id,
            SearchId = Guid.NewGuid(),
            Address = address,
            Subject = "Jamaica in March",
            HtmlBody = "<p>Three rooms</p>",
            TextBody = "Three rooms",
        };
    }
}
