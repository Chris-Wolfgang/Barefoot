using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /runs/{id}/searches/{searchId}/complete</c> stores a search's digest for a run, for a
/// caller who may execute runs (Barefoot#103; DESIGN §5, §9).
/// </summary>
public sealed class SearchCompletionEndpointsTests
{
    private const string Route = "/runs/{id:guid}/searches/{searchId:guid}/complete";

    private static readonly Guid RunId = Guid.Parse("75000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("75000000-0000-4000-8000-000000000002");

    private static readonly Guid OtherSearchId = Guid.Parse("75000000-0000-4000-8000-000000000003");

    private static readonly Guid Owner = Guid.Parse("75000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 6, 40, 0, TimeSpan.Zero);

    private readonly InMemoryDigestSource _source = new();

    private readonly InMemoryDigestStore _store = new();

    private readonly SearchCompletion _completion;



    public SearchCompletionEndpointsTests()
    {
        _completion = new SearchCompletion
        (
            _source,
            _store,
            new TestDigestLinks(),
            new DigestLayout("Example Trips", "for example resorts", MaxRoomsPerResort: 3),
            TestClock.At(Now),
            new InMemoryIssueStore()
        );
    }



    [Fact]
    public async Task MapSearchCompletion_when_the_api_is_built_maps_a_POST_that_needs_ExecuteRuns()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app);

        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ExecuteRuns),
            Assert.Single(endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()).Policy
        );
        Assert.Equal(SearchCompletionEndpoints.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Runs"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal
        (
            "Stores the search's digest for the run, to be sent later, and says how the run went for the search.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
    }



    [Fact]
    public async Task MapSearchCompletion_when_the_api_is_built_lists_each_problem_status_of_the_route()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal([401, 403, 404, 409, 503], problems);
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_is_downloaded_stores_its_digest_and_answers_the_outcome()
    {
        Hold(SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(1, 2, 0, 0));

        var result = await SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, _completion, CancellationToken.None);

        Assert.Equal(new SearchRunResponse(SearchId, RunStatus.Incomplete), result.Value);
        Assert.Equal(SearchId, Assert.Single(_store.Stored).SearchId);
    }



    [Fact]
    public async Task CompleteAsync_when_the_search_is_not_part_of_the_run_is_refused_with_not_found()
    {
        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchCompletionEndpoints.CompleteAsync(RunId, OtherSearchId, _completion, CancellationToken.None)
        );

        Assert.Same(RunErrors.SearchNotFound, exception.Code);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_lookups_still_wait_is_refused_as_not_settled_and_stores_nothing()
    {
        Hold(SearchRunStage.Downloaded);
        _source.HoldProgress(RunId, SearchId, new DigestProgress(1, 2, 0, 0) { WaitingCount = 1 });

        var exception = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, _completion, CancellationToken.None)
        );

        Assert.Same(RunErrors.SearchNotSettled, exception.Code);
        Assert.Empty(_store.Stored);
    }



    [Fact]
    public async Task CompleteAsync_when_given_no_completion_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "completion",
            () => SearchCompletionEndpoints.CompleteAsync(RunId, SearchId, null!, CancellationToken.None)
        );
    }



    private void Hold(SearchRunStage stage)
    {
        _source.Hold
        (
            RunId,
            new DigestSearch
            {
                SearchId = SearchId,
                Name = "Winter week",
                OwnerId = Owner,
                OwnerAddress = "lee@example.com",
                ExtraAddresses = [],
                RunStartedUtc = Now,
                FirstCheckIn = new DateOnly(2027, 4, 1),
                LastCheckIn = new DateOnly(2027, 4, 29),
                NightCount = 7,
                AdultCount = 2,
                DepartureAirportCodes = [],
                Levels = [],
                Views = [],
                Types = [],
                RequiredFeatures = [],
                Resorts = [],
            }
        );
        _store.Hold(RunId, SearchId, stage);
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + Route, StringComparison.Ordinal));
    }
}
