using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /runs</c> and <c>GET /runs/current</c> read the history and the run in flight for a caller
/// who may read runs (Barefoot#117, Barefoot#118).
/// </summary>
public sealed class RunsEndpointsTests
{
    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunMonitorStore _store = new();



    [Theory]
    [InlineData("/runs", RunsEndpoints.ListOperationId)]
    [InlineData("/runs/current", RunsEndpoints.CurrentOperationId)]
    public async Task MapRuns_when_the_api_is_built_maps_a_route_that_needs_ReadRuns(string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains("GET")
            );

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ReadRuns),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Runs"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
    }



    [Fact]
    public async Task ListAsync_when_runs_are_over_answers_the_page_the_service_gives()
    {
        var run = new PastRun
        (
            RunId,
            "schedule",
            RunStatus.Complete,
            Now,
            ResumedUtc: null,
            Now.AddMinutes(10),
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(2, 2, 0),
            new WorkProgress(0, 0, 0),
            SentDigestCount: 1,
            FailedDigestCount: 0
        );
        _store.Hold(run);

        var answer = await RunsEndpoints.ListAsync(after: null, before: null, sort: "started", size: 5, new RunMonitorService(_store), CancellationToken.None);

        var row = Assert.Single(answer.Value!.Items);
        Assert.Equal(RunId, row.Id);
        Assert.Equal(10, row.DurationMinutes);
        Assert.Equal(5, _store.LastQuery!.Size);
        Assert.False(_store.LastQuery.Sort.IsDescending);
    }



    [Fact]
    public async Task CurrentAsync_when_no_run_is_in_progress_answers_no_content()
    {
        var answer = await RunsEndpoints.CurrentAsync(new RunMonitorService(_store), CancellationToken.None);

        Assert.IsType<NoContent>(answer.Result);
    }



    [Fact]
    public async Task CurrentAsync_when_a_run_is_in_progress_answers_it()
    {
        _store.Current = new RunProgressResponse
        (
            RunId,
            "schedule",
            Now,
            "worker-1",
            Now,
            new WorkProgress(1, 3, 0),
            new WorkProgress(0, 1, 0),
            []
        );

        var answer = await RunsEndpoints.CurrentAsync(new RunMonitorService(_store), CancellationToken.None);

        Assert.Same(_store.Current, Assert.IsType<Ok<RunProgressResponse>>(answer.Result).Value);
    }
}
