using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Business.SystemStatus;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary><c>GET /system/dashboard</c>: the Admin's System dashboard (DESIGN §12; Barefoot#115).</summary>
public sealed class SystemDashboardEndpointTests
{
    [Fact]
    public async Task MapSystemDashboard_when_the_api_is_built_maps_the_route_for_ManageSettings_behind_the_gate()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/system/dashboard", StringComparison.Ordinal));

        Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(SystemDashboardEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["System"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            "Answers the System dashboard: the last run, the budget, this month's digests and what needs attention.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageSettings)],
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
    public async Task GetAsync_when_called_answers_the_dashboard()
    {
        var runs = new InMemoryRunMonitorStore();
        var store = new InMemorySystemStatusStore { Counts = new DashboardCounts(4, 0, 2, 1, 3, 0) };
        var dashboard = new SystemDashboard(new RunMonitorService(runs), runs, store, TestClock.Create());

        var answer = await SystemDashboardEndpoint.GetAsync(dashboard, CancellationToken.None);

        Assert.Equal((4, 2, 1, 3), (answer.Value!.MonthSentDigestCount, answer.Value.UserCount, answer.Value.ActiveUserCount, answer.Value.ActiveSearchCount));
    }



    [Fact]
    public async Task GetAsync_when_given_no_dashboard_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("dashboard", () => SystemDashboardEndpoint.GetAsync(null!, CancellationToken.None));
    }
}
