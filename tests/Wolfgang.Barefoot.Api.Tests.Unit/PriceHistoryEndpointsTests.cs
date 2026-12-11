using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /searches/{searchId}/price-history/options</c> and <c>GET /searches/{searchId}/price-history</c>:
/// the Price history screen, for any caller who may read their own data (DESIGN §12; Barefoot#100,
/// #101, #102).
/// </summary>
public sealed class PriceHistoryEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("79000000-0000-4000-8000-000000000001");

    private static readonly Guid SearchId = Guid.Parse("79000000-0000-4000-8000-000000000002");

    private static readonly Guid Bay = Guid.Parse("79000000-0000-4000-8000-000000000003");

    private static readonly Guid Ocean = Guid.Parse("79000000-0000-4000-8000-000000000004");

    private static readonly Guid Phl = Guid.Parse("79000000-0000-4000-8000-000000000005");

    private static readonly DateOnly CheckIn = new(2027, 2, 6);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryPriceHistoryStore _store = new();

    private readonly PriceHistoryService _history;



    public PriceHistoryEndpointsTests()
    {
        _store.Searches[SearchId] = new PriceHistorySearch(Pat, NightCount: 7, AdultCount: 2, ChildCount: 0, InfantCount: 0, Cabin: null, [Bay]);
        _history = new PriceHistoryService(_store, new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] });
    }



    [Theory]
    [InlineData("/searches/{searchId:guid}/price-history/options", PriceHistoryEndpoints.OptionsOperationId, "Lists the rooms and check-in dates one search captured at one of its resorts.")]
    [InlineData("/searches/{searchId:guid}/price-history", PriceHistoryEndpoints.GetOperationId, "Reads every capture of one room on one check-in date, oldest first, with the change since the one before.")]
    public async Task MapPriceHistory_when_the_api_is_built_maps_the_route_for_ReadOwn_with_its_summary_and_problems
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
        Assert.Equal([PriceHistoryEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal(summary, endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ReadOwn)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            [400, 401, 403, 404, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task GetOptionsAsync_when_called_answers_what_the_pickers_offer()
    {
        _store.Rooms.Add(new StoredRoom(Ocean, "Ocean suite", CheckIn));

        var result = await PriceHistoryEndpoints.GetOptionsAsync(SearchId, Bay, _history, CancellationToken.None);

        Assert.Equal([new PriceHistoryRoomOption(Ocean, "Ocean suite")], result.Value!.Rooms);
        Assert.Equal((SearchId, Bay), _store.LastRoomsRead);
    }



    [Fact]
    public async Task GetAsync_when_called_answers_the_captures_of_the_room_asked_for()
    {
        _store.Prices.Add(new StoredPrice(Now, 4800m, 700m));

        var result = await PriceHistoryEndpoints.GetAsync
        (
            SearchId,
            new PriceHistoryParameters(Bay, Ocean, CheckIn, Phl),
            _history,
            CancellationToken.None
        );

        Assert.Equal(5500m, Assert.Single(result.Value!.Captures).TotalAmount);
        Assert.Equal((Ocean, Phl, Pat), (_store.LastLookup!.RoomCategoryId, _store.LastLookup.DepartureAirportId, _store.LastLookup.OwnerId));
    }



    [Fact]
    public void QueryFor_when_no_scope_is_given_asks_for_the_callers_own_captures()
    {
        var from = new DateOnly(2026, 11, 1);

        var query = new PriceHistoryParameters(Bay, Ocean, CheckIn, Phl, from).QueryFor(SearchId);

        Assert.Equal(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Phl, from, PriceHistoryScope.Mine), query);
    }



    [Fact]
    public void QueryFor_when_a_scope_is_given_asks_for_it()
    {
        var query = new PriceHistoryParameters(Bay, Ocean, CheckIn, Scope: PriceHistoryScope.AllUsers).QueryFor(SearchId);

        Assert.Equal(PriceHistoryScope.AllUsers, query.Scope);
    }



    [Fact]
    public async Task GetAsync_when_given_no_service_or_parameters_throws_and_so_do_the_options()
    {
        var parameters = new PriceHistoryParameters(Bay, Ocean, CheckIn);

        await Assert.ThrowsAsync<ArgumentNullException>("parameters", () => PriceHistoryEndpoints.GetAsync(SearchId, null!, _history, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("history", () => PriceHistoryEndpoints.GetAsync(SearchId, parameters, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("history", () => PriceHistoryEndpoints.GetOptionsAsync(SearchId, Bay, null!, CancellationToken.None));
    }
}
