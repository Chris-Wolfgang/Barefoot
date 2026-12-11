using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /dashboard</c> and <c>GET /dashboard/recent-results</c>: the caller's Dashboard, for any
/// caller who may read their own data (DESIGN §12; Barefoot#112).
/// </summary>
public sealed class DashboardEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("77000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDashboardStore _store = new();

    private readonly DashboardService _dashboard;



    public DashboardEndpointsTests()
    {
        _dashboard = new DashboardService
        (
            _store,
            new InMemoryResultStore(),
            new InMemoryDigestSource(),
            new TestCaller { PersonId = Pat, Roles = [AppRoles.Viewer] }
        );
    }



    [Theory]
    [InlineData("/dashboard", DashboardEndpoints.GetOperationId, "Reads the caller's status strip, biggest price movers and latest digest.")]
    [InlineData("/dashboard/recent-results", DashboardEndpoints.RecentOperationId, "Lists the caller's searches on their last ten runs, the latest run first.")]
    public async Task MapDashboard_when_the_api_is_built_maps_the_route_for_ReadOwn_with_its_summary_and_problems
    (
        string route,
        string operationId,
        string summary
    )
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.SequenceEqual(["GET"])
            );

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([DashboardEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ReadOwn)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            [401, 403, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task GetAsync_when_called_answers_the_callers_Dashboard()
    {
        _store.Strip = new DashboardStrip(3, Now, LastDigestUtc: null);

        var result = await DashboardEndpoints.GetAsync(_dashboard, CancellationToken.None);

        Assert.Equal(3, result.Value!.ActiveSearchCount);
        Assert.Equal(Pat, _store.LastPersonId);
    }



    [Fact]
    public async Task ListRecentAsync_when_called_answers_the_callers_recent_results()
    {
        _store.Recent.Add
        (
            new SearchRunFacts
            {
                SearchId = Guid.NewGuid(),
                SearchName = "Winter week",
                NightCount = 7,
                AdultCount = 2,
                RunId = Guid.NewGuid(),
                SearchRunId = Guid.NewGuid(),
                RunStartedUtc = Now,
                Outcome = RunStatus.Complete,
                SkipReason = "window passed",
            }
        );

        var result = await DashboardEndpoints.ListRecentAsync(_dashboard, CancellationToken.None);

        Assert.Equal("Winter week", Assert.Single(result.Value!).SearchName);
    }



    [Fact]
    public async Task GetAsync_when_given_no_service_throws_and_so_does_the_list()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("dashboard", () => DashboardEndpoints.GetAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("dashboard", () => DashboardEndpoints.ListRecentAsync(null!, CancellationToken.None));
    }
}
