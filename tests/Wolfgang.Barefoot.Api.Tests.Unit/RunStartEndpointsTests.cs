using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /runs</c> starts a run and <c>POST /runs/resume</c> resumes the last unfinished one, for a
/// caller who may execute runs (Barefoot#74, Barefoot#79; ADR 0019).
/// </summary>
public sealed class RunStartEndpointsTests
{
    private static readonly Guid Earlier = Guid.Parse("72000000-0000-4000-8000-000000000001");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunStarter _starter;



    public RunStartEndpointsTests()
    {
        _starter = new RunStarter
        (
            _store,
            new InMemorySettings(),
            TestClock.At(Now),
            new RunNotices(new InMemoryRunNoticeStore(), new InMemoryIssueStore())
        );
    }



    [Theory]
    [InlineData("/runs", RunStartEndpoints.StartOperationId, "Starts a run over every active search, with its whole work list; 409 while a worker holds a lease or claimed work within one lease length.")]
    [InlineData("/runs/resume", RunStartEndpoints.ResumeOperationId, "Puts the last unfinished run back in progress; 404 when there is none, 409 while a worker holds a lease or claimed work within one lease length.")]
    public async Task MapRunStarts_when_the_api_is_built_maps_a_POST_that_needs_ExecuteRuns(string route, string operationId, string summary)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app, route);

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ExecuteRuns),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Runs"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
    }



    [Theory]
    [InlineData("/runs", new[] { 400, 401, 403, 409, 503 })]
    [InlineData("/runs/resume", new[] { 401, 403, 404, 409, 503 })]
    public async Task MapRunStarts_when_the_api_is_built_lists_each_problem_status_of_the_route(string route, int[] statuses)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app, route)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal(statuses, problems);
    }



    [Fact]
    public async Task StartAsync_when_no_worker_holds_a_lease_creates_the_run_and_answers_201_at_the_run_in_flight()
    {
        var result = await RunStartEndpoints.StartAsync(new StartRunRequest("schedule"), _starter, CancellationToken.None);

        Assert.Equal(ApiHost.RoutePrefix + "/runs/current", result.Location);
        Assert.Equal(RunStatus.InProgress, result.Value!.Status);
        Assert.Equal("schedule", Assert.Single(_store.Created).Trigger);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task StartAsync_when_no_trigger_is_given_is_refused_as_malformed_and_creates_nothing(string? trigger)
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunStartEndpoints.StartAsync(new StartRunRequest(trigger!), _starter, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, exception.Code);
        Assert.Empty(_store.Created);
    }



    [Fact]
    public async Task StartAsync_when_the_body_is_missing_is_refused_as_malformed()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunStartEndpoints.StartAsync(null, _starter, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, exception.Code);
    }



    [Fact]
    public async Task StartAsync_when_a_worker_holds_a_lease_is_refused_with_in_progress()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, Now.AddMinutes(1), LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunStartEndpoints.StartAsync(new StartRunRequest("schedule"), _starter, CancellationToken.None)
        );

        Assert.Same(RunErrors.InProgress, exception.Code);
        Assert.Empty(_store.Created);
    }



    [Fact]
    public async Task ResumeAsync_when_the_last_run_did_not_succeed_answers_it_back_in_progress()
    {
        _store.Hold(new RunState(Earlier, RunStatus.Incomplete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
        _store.SetWork(Earlier, new RunWork([], [], [], []));

        var result = await RunStartEndpoints.ResumeAsync(_starter, CancellationToken.None);

        Assert.Equal(Earlier, result.Value!.Id);
        Assert.Equal(RunStatus.InProgress, result.Value.Status);
        Assert.Equal((Earlier, Now), Assert.Single(_store.Reopened));
    }



    [Fact]
    public async Task ResumeAsync_when_there_is_nothing_to_resume_is_refused_with_not_found()
    {
        _store.Hold(new RunState(Earlier, RunStatus.Complete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunStartEndpoints.ResumeAsync(_starter, CancellationToken.None)
        );

        Assert.Same(RunErrors.NothingToResume, exception.Code);
        Assert.Equal(404, exception.Code.Status);
        Assert.Empty(_store.Reopened);
    }



    [Fact]
    public async Task StartAsync_when_given_no_starter_throws_and_so_does_ResumeAsync()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "starter",
            () => RunStartEndpoints.StartAsync(new StartRunRequest("schedule"), null!, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "starter",
            () => RunStartEndpoints.ResumeAsync(null!, CancellationToken.None)
        );
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app, string route)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains("POST")
            );
    }
}
