using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Tests.Unit.Readiness;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary><c>GET /system/running</c>: which builds are running (DESIGN §12; Barefoot#115).</summary>
public sealed class SystemRunningEndpointTests
{
    private readonly InMemoryRunMonitorStore _runs = new();



    [Fact]
    public async Task MapSystemRunning_when_the_api_is_built_maps_the_route_for_ManageSettings_behind_the_gate()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + "/system/running", StringComparison.Ordinal));

        Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(SystemRunningEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["System"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            "Says which builds are running: this API's, the database schema's and the last worker's.",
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
    public async Task GetAsync_when_a_worker_has_claimed_work_answers_the_api_the_schema_and_the_worker()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Behind));
        var seen = new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);
        _runs.LastWorker = new LastWorker("scraper-home", "1.2.0", seen);

        var answer = await SystemRunningEndpoint.GetAsync(readiness, _runs, CancellationToken.None);

        var api = VersionEndpoint.Current;
        Assert.Equal
        (
            new RunningResponse(api.BuildVersion, api.ContractVersion, api.Revision, "001_a", false, "scraper-home", "1.2.0", seen),
            answer.Value
        );
    }



    [Fact]
    public async Task GetAsync_when_the_schema_is_current_and_no_worker_was_seen_says_so()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        var answer = await SystemRunningEndpoint.GetAsync(readiness, _runs, CancellationToken.None);

        Assert.Equal(("002_b", true, (string?)null, (string?)null, (DateTimeOffset?)null), (answer.Value!.SchemaMigration, answer.Value.SchemaUpToDate, answer.Value.WorkerName, answer.Value.WorkerBuildVersion, answer.Value.WorkerLastSeenUtc));
    }



    [Fact]
    public async Task GetAsync_when_no_probe_has_read_the_schema_answers_no_migration_and_not_up_to_date()
    {
        var readiness = Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create());

        var answer = await SystemRunningEndpoint.GetAsync(readiness, _runs, CancellationToken.None);

        Assert.Equal((null, false), (answer.Value!.SchemaMigration, answer.Value.SchemaUpToDate));
    }



    [Fact]
    public async Task GetAsync_when_given_no_readiness_or_store_throws()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        await Assert.ThrowsAsync<ArgumentNullException>("readiness", () => SystemRunningEndpoint.GetAsync(null!, _runs, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("runs", () => SystemRunningEndpoint.GetAsync(readiness, null!, CancellationToken.None));
    }
}
