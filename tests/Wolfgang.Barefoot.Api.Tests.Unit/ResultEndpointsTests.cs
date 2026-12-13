using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The Results reads: three routes for a caller who may read their own data, each answering with
/// what <see cref="IResultService"/> gives.
/// </summary>
public sealed class ResultEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid RunId = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Part = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);



    [Theory]
    [InlineData("/searches/{searchId:guid}/runs", ResultEndpoints.ListRunsOperationId)]
    [InlineData("/results/{searchRunId:guid}/summary", ResultEndpoints.SummaryOperationId)]
    [InlineData("/results/{searchRunId:guid}", ResultEndpoints.ListOperationId)]
    [InlineData("/flight-sets/{flightSetId:guid}/options", ResultEndpoints.ListFlightOptionsOperationId)]
    public async Task MapResults_when_the_api_is_built_maps_a_route_that_needs_ReadOwn(string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Results"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ReadOwn)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
    }



    [Fact]
    public async Task ListRuns_when_called_answers_with_the_runs_of_the_search()
    {
        var body = await CallAsync("/searches/{searchId:guid}/runs", ("searchId", Mine), query: "?size=5");

        Assert.Contains($"\"searchRunId\":\"{Part}\"", body, StringComparison.Ordinal);
        Assert.Contains("\"totalCount\":1", body, StringComparison.Ordinal);
    }



    [Fact]
    public async Task GetSummary_when_called_answers_with_the_summary_of_the_run()
    {
        var body = await CallAsync("/results/{searchRunId:guid}/summary", ("searchRunId", Part), query: "");

        Assert.Contains("\"foundCount\":2", body, StringComparison.Ordinal);
        Assert.Contains("\"matchCount\":1", body, StringComparison.Ordinal);
    }



    [Fact]
    public async Task List_when_no_scope_is_named_lists_the_matches_and_passes_the_find()
    {
        var all = await CallAsync("/results/{searchRunId:guid}", ("searchRunId", Part), query: "?scope=Everything&find=garden&sort=-totalAmount");
        var matching = await CallAsync("/results/{searchRunId:guid}", ("searchRunId", Part), query: "");

        Assert.Contains("\"totalCount\":1", all, StringComparison.Ordinal);
        Assert.Contains("\"roomName\":\"Garden room\"", all, StringComparison.Ordinal);
        Assert.Contains("\"totalCount\":1", matching, StringComparison.Ordinal);
        Assert.Contains("\"roomName\":\"Suite\"", matching, StringComparison.Ordinal);
    }



    private static async Task<string> CallAsync(string route, (string Name, Guid Value) routeValue, string query)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IResultService>(Service());
        await using var app = builder.Build();
        app.MapResults();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.RouteValues[routeValue.Name] = routeValue.Value.ToString();
        httpContext.Request.QueryString = new QueryString(query.Length == 0 ? null : query);
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal));
        await endpoint.RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;

        return await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
    }



    private static ResultService Service()
    {
        var store = new InMemoryResultStore();
        store.HoldSearch(Mine, Pat);
        store.HoldRun(Mine, RunId, new ResultRunResponse(Part, new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero), RunStatus.Complete));

        var source = new InMemoryDigestSource();
        source.Hold
        (
            RunId,
            new DigestSearch
            {
                SearchId = Mine,
                Name = "Winter week",
                OwnerId = Pat,
                OwnerAddress = "pat@example.com",
                ExtraAddresses = [],
                RunStartedUtc = new DateTimeOffset(2026, 11, 4, 6, 0, 0, TimeSpan.Zero),
                FirstCheckIn = CheckIn,
                LastCheckIn = CheckIn,
                NightCount = 7,
                AdultCount = 2,
                DepartureAirportCodes = [],
                Levels = [Club],
                Views = [],
                Types = [],
                RequiredFeatures = [],
                Resorts = [new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: null, WasLookedUp: true)],
            }
        );
        source.HoldFound(RunId, Mine, [Room("Garden room", 4800m, 1), Room("Suite", 6100m, 2) with { Level = Club }]);

        return new ResultService(store, source, new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] }, new InMemorySettings());
    }



    private static FoundRoom Room(string name, decimal amount, byte number)
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = name,
            RoomResultId = new Guid([number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
            RoomCategoryCode = name,
            TotalAmount = amount,
        };
    }
}
