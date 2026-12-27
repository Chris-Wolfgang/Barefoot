using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The scraper's two <c>claim</c> calls lease one piece of a run's work at a time, for a caller who may
/// execute runs; the API sets the lease (Barefoot#76; ADR 0003).
/// </summary>
public sealed class RunClaimEndpointsTests
{
    private static readonly Guid RunId = Guid.Parse("70000000-0000-4000-8000-000000000001");

    private static readonly Guid OtherRunId = Guid.Parse("70000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private static readonly ClaimRequest Worker = new("worker-1");

    private readonly InMemoryRunStore _store = new();

    private readonly RunClaims _claims;



    public RunClaimEndpointsTests()
    {
        _claims = new RunClaims(_store, new InMemorySettings(), TestClock.At(Now));
        _store.Hold(new RunState(RunId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));
    }



    [Theory]
    [InlineData("/runs/{id:guid}/requests/claim", RunClaimEndpoints.ClaimLookupOperationId, "Leases the next room lookup of the run, in run order; 204 when none is left.")]
    [InlineData("/runs/{id:guid}/flight-sets/claim", RunClaimEndpoints.ClaimFlightSetOperationId, "Leases the next flight set of the run; 204 when none is left.")]
    public async Task MapRunClaims_when_the_api_is_built_maps_a_POST_that_needs_ExecuteRuns(string route, string operationId, string summary)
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
    [InlineData("/runs/{id:guid}/requests/claim")]
    [InlineData("/runs/{id:guid}/flight-sets/claim")]
    public async Task MapRunClaims_when_the_api_is_built_lists_each_problem_status_of_the_route(string route)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app, route)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal([400, 401, 403, 404, 409, 503], problems);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_waits_answers_it_with_the_lease_the_API_set()
    {
        var lookup = Lookup();
        _store.Hold(RunId, lookup);

        var result = await RunClaimEndpoints.ClaimLookupAsync(RunId, Worker, _claims, CancellationToken.None);

        var claimed = Assert.IsType<Ok<ClaimedLookup>>(result.Result).Value!;
        Assert.Equal(lookup.RequestId, claimed.RequestId);
        Assert.Equal(Now.AddSeconds(300), claimed.LeaseExpiresUtc);
        Assert.Equal(new WorkClaim(RunId, "worker-1", Now, Now.AddSeconds(300)), Assert.Single(_store.Claims));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_no_lookup_is_left_answers_204()
    {
        var result = await RunClaimEndpoints.ClaimLookupAsync(RunId, Worker, _claims, CancellationToken.None);

        Assert.IsType<NoContent>(result.Result);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_a_flight_set_waits_answers_it_with_the_lease_the_API_set()
    {
        var flights = Flights();
        _store.Hold(RunId, flights);

        var result = await RunClaimEndpoints.ClaimFlightSetAsync(RunId, Worker, _claims, CancellationToken.None);

        var claimed = Assert.IsType<Ok<ClaimedFlightSet>>(result.Result).Value!;
        Assert.Equal(flights.FlightSetId, claimed.FlightSetId);
        Assert.Equal(Now.AddSeconds(300), claimed.LeaseExpiresUtc);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_no_flight_set_is_left_answers_204()
    {
        var result = await RunClaimEndpoints.ClaimFlightSetAsync(RunId, Worker, _claims, CancellationToken.None);

        Assert.IsType<NoContent>(result.Result);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ClaimLookupAsync_when_no_worker_is_named_is_refused_as_malformed_and_claims_nothing(string? worker)
    {
        _store.Hold(RunId, Lookup());

        var lookup = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunClaimEndpoints.ClaimLookupAsync(RunId, new ClaimRequest(worker!), _claims, CancellationToken.None)
        );
        var flights = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunClaimEndpoints.ClaimFlightSetAsync(RunId, new ClaimRequest(worker!), _claims, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, lookup.Code);
        Assert.Same(GeneralErrors.Malformed, flights.Code);
        Assert.Empty(_store.Claims);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_body_is_missing_is_refused_as_malformed()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunClaimEndpoints.ClaimLookupAsync(RunId, null!, _claims, CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, exception.Code);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_there_is_no_such_run_is_refused_with_not_found()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => RunClaimEndpoints.ClaimLookupAsync(OtherRunId, Worker, _claims, CancellationToken.None)
        );

        Assert.Same(RunErrors.NotFound, exception.Code);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_given_no_claims_throws_and_so_does_ClaimFlightSetAsync()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "claims",
            () => RunClaimEndpoints.ClaimLookupAsync(RunId, Worker, null!, CancellationToken.None)
        );
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "claims",
            () => RunClaimEndpoints.ClaimFlightSetAsync(RunId, Worker, null!, CancellationToken.None)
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



    private static ClaimedLookup Lookup()
    {
        return new ClaimedLookup
        (
            Guid.NewGuid(),
            Guid.Empty,
            Now,
            "RES1",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            2,
            0,
            0
        );
    }



    private static ClaimedFlightSet Flights()
    {
        return new ClaimedFlightSet
        (
            Guid.NewGuid(),
            Guid.Empty,
            Now,
            "RES1",
            "HHH",
            "GGG",
            new DateOnly(2027, 3, 10),
            new DateOnly(2027, 3, 17),
            Cabin.Business,
            2,
            0,
            0
        );
    }
}
