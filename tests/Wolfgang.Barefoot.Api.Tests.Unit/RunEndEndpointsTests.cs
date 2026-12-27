using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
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
/// <c>POST /runs/{id}/finish</c> and <c>POST /runs/{id}/abort</c> end a run, for a caller who may
/// execute runs (Barefoot#78; DESIGN §5).
/// </summary>
public sealed class RunEndEndpointsTests
{
    private static readonly Guid RunId = Guid.Parse("73000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("73000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunEnding _ending;



    public RunEndEndpointsTests()
    {
        _ending = new RunEnding(_store, new InMemorySettings(), TestClock.At(Now));
        _store.Hold(new RunState(RunId, RunStatus.InProgress, Now.AddMinutes(3), LastClaimUtc: null));
    }



    [Theory]
    [InlineData("/runs/{id:guid}/finish", RunEndEndpoints.FinishOperationId, "Ends the run and says how it ended: Complete, Incomplete or Failed.")]
    [InlineData("/runs/{id:guid}/abort", RunEndEndpoints.AbortOperationId, "Ends the run early, with the worker's reason; what is left waits for a resume.")]
    public async Task MapRunEnds_when_the_api_is_built_maps_a_POST_that_needs_ExecuteRuns(string route, string operationId, string summary)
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
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
    }



    [Theory]
    [InlineData("/runs/{id:guid}/finish", new[] { 401, 403, 404, 409, 503 })]
    [InlineData("/runs/{id:guid}/abort", new[] { 400, 401, 403, 404, 409, 503 })]
    public async Task MapRunEnds_when_the_api_is_built_lists_each_problem_status_of_the_route(string route, int[] statuses)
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
    public async Task FinishAsync_when_the_run_is_in_progress_ends_it_and_answers_how_it_ended()
    {
        var result = await RunEndEndpoints.FinishAsync(RunId, _ending, CancellationToken.None);

        Assert.Equal(RunId, result.Value!.Id);
        Assert.Equal(RunStatus.Failed, result.Value.Status);
        Assert.Null(Assert.Single(_store.Closures).AbortReason);
    }



    [Fact]
    public async Task FinishAsync_when_there_is_no_such_run_is_refused_with_not_found()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunEndEndpoints.FinishAsync(OtherRunId, _ending, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotFound, exception.Code);
        Assert.Empty(_store.Closures);
    }



    [Fact]
    public async Task AbortAsync_when_a_reason_is_given_ends_the_run_with_it_and_answers_204()
    {
        var result = await RunEndEndpoints.AbortAsync(RunId, new AbortRunRequest("The site answered 429 five times."), _ending, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Equal("The site answered 429 five times.", Assert.Single(_store.Closures).AbortReason);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AbortAsync_when_no_reason_is_given_is_refused_as_malformed_and_ends_nothing(string? reason)
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunEndEndpoints.AbortAsync(RunId, new AbortRunRequest(reason!), _ending, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, exception.Code);
        Assert.Empty(_store.Closures);
    }



    [Fact]
    public async Task AbortAsync_when_the_body_is_missing_is_refused_as_malformed()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunEndEndpoints.AbortAsync(RunId, null, _ending, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, exception.Code);
    }



    [Fact]
    public async Task FinishAsync_when_given_no_ending_throws_and_so_does_AbortAsync()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "ending",
            () => RunEndEndpoints.FinishAsync(RunId, null!, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "ending",
            () => RunEndEndpoints.AbortAsync(RunId, new AbortRunRequest("stop"), null!, CancellationToken.None)
        );
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app, string route)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));
    }
}
