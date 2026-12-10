using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The scraper's two <c>result</c> calls store what a claimed lookup found, for a caller who may
/// execute runs, and are safe to repeat (Barefoot#77; ADR 0012 §4).
/// </summary>
public sealed class RunResultEndpointsTests
{
    private static readonly Guid RunId = Guid.Parse("71000000-0000-4000-8000-000000000001");

    private static readonly Guid RequestId = Guid.Parse("71000000-0000-4000-8000-000000000002");

    private static readonly Guid FlightSetId = Guid.Parse("71000000-0000-4000-8000-000000000003");

    private static readonly Guid Attempt = Guid.Parse("71000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryRunStore _store = new();

    private readonly RunResults _results;



    public RunResultEndpointsTests()
    {
        _results = new RunResults(_store, TestClock.At(Now));
        _store.SetLookupAttempt(RunId, RequestId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
        _store.SetFlightSetAttempt(RunId, FlightSetId, new WorkAttempt(Attempt, Now.AddMinutes(3), ResultSha256: null));
    }



    [Theory]
    [InlineData("/runs/{id:guid}/requests/{requestId:guid}/result", RunResultEndpoints.ReportRoomsOperationId, "Reports what a claimed room lookup found; the same body again for the attempt changes nothing.")]
    [InlineData("/runs/{id:guid}/flight-sets/{flightSetId:guid}/result", RunResultEndpoints.ReportFlightsOperationId, "Reports what a claimed flight set found; the same body again for the attempt changes nothing.")]
    public async Task MapRunResults_when_the_api_is_built_maps_a_POST_that_needs_ExecuteRuns(string route, string operationId, string summary)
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
    [InlineData("/runs/{id:guid}/requests/{requestId:guid}/result")]
    [InlineData("/runs/{id:guid}/flight-sets/{flightSetId:guid}/result")]
    public async Task MapRunResults_when_the_api_is_built_lists_each_problem_status_of_the_route(string route)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app, route)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal([400, 401, 403, 404, 409, 422, 503], problems);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_attempt_is_current_stores_the_result_and_answers_204()
    {
        var result = await RunResultEndpoints.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null), _results, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Equal(WorkStatus.Succeeded, Assert.Single(_store.StoredRooms).Status);
    }



    [Fact]
    public async Task ReportFlightsAsync_when_the_attempt_is_current_stores_the_result_and_answers_204()
    {
        var result = await RunResultEndpoints.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, Options: null, "The page timed out."), _results, CancellationToken.None);

        Assert.IsType<NoContent>(result);
        Assert.Equal(WorkStatus.Failed, Assert.Single(_store.StoredFlights).Status);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_body_is_missing_is_refused_as_malformed_and_so_is_ReportFlightsAsync()
    {
        var rooms = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunResultEndpoints.ReportRoomsAsync(RunId, RequestId, null, _results, CancellationToken.None)
        );
        var flights = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunResultEndpoints.ReportFlightsAsync(RunId, FlightSetId, null, _results, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, rooms.Code);
        Assert.Same(GeneralErrors.Malformed, flights.Code);
        Assert.Empty(_store.StoredRooms);
        Assert.Empty(_store.StoredFlights);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_the_attempt_is_not_the_current_one_is_refused_and_stores_nothing()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunResultEndpoints.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Guid.NewGuid(), [], Error: null), _results, CancellationToken.None)
        );

        Assert.Same(RunErrors.AttemptSuperseded, exception.Code);
        Assert.Empty(_store.StoredRooms);
    }



    [Fact]
    public async Task ReportRoomsAsync_when_given_no_results_throws_and_so_does_ReportFlightsAsync()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "results",
            () => RunResultEndpoints.ReportRoomsAsync(RunId, RequestId, new RoomsResult(Attempt, [], Error: null), null!, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "results",
            () => RunResultEndpoints.ReportFlightsAsync(RunId, FlightSetId, new FlightsResult(Attempt, [], Error: null), null!, CancellationToken.None)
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
