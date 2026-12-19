using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class ReferenceDataEndpointsTests
{
    private static readonly DateTimeOffset Seen = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);



    [Theory]
    [InlineData("/catalog/status", ReferenceDataEndpoints.StatusOperationId)]
    [InlineData("/airports", ReferenceDataEndpoints.AirportsOperationId)]
    [InlineData("/resorts", ReferenceDataEndpoints.ResortsOperationId)]
    [InlineData("/vocabulary", ReferenceDataEndpoints.VocabularyOperationId)]
    public async Task MapReferenceData_when_the_api_is_built_maps_a_ReadOwn_route_under_the_prefix(string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ReadOwn), endpoint.Metadata.GetRequiredMetadata<IAuthorizeData>().Policy);
        Assert.Equal(operationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal([ReferenceDataEndpoints.Tag], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
        Assert.Equal(["GET"], endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
    }



    [Fact]
    public async Task GetStatusAsync_when_a_snapshot_was_applied_answers_when()
    {
        var store = new InMemoryReferenceDataStore { LastRefresh = Seen };

        var status = await ReferenceDataEndpoints.GetStatusAsync(new ReferenceData(store), CancellationToken.None);

        Assert.Equal(new CatalogStatusResponse(Seen), status);
    }



    [Fact]
    public async Task ListAirportsAsync_when_the_caller_is_an_Admin_tells_the_search_counts()
    {
        var page = await ListAirportsAsync(AppRoles.Admin, find: null, sort: null, size: null);

        Assert.Equal([2, 0], page.Items.Select(airport => airport.SearchCount));
    }



    [Fact]
    public async Task ListAirportsAsync_when_the_caller_is_a_Viewer_hides_the_search_counts()
    {
        var page = await ListAirportsAsync(AppRoles.Viewer, find: null, sort: null, size: null);

        Assert.Equal(["MBJ", "UVF"], page.Items.Select(airport => airport.Code));
        Assert.All(page.Items, airport => Assert.Null(airport.SearchCount));
    }



    [Fact]
    public async Task ListAirportsAsync_when_given_find_and_a_page_lists_only_the_matches_of_that_page()
    {
        var found = await ListAirportsAsync(AppRoles.Viewer, find: "hewanorra", sort: null, size: null);
        var first = await ListAirportsAsync(AppRoles.Viewer, find: null, sort: "-code", size: 1);

        Assert.Equal(["UVF"], found.Items.Select(airport => airport.Code));
        Assert.Equal(["UVF"], first.Items.Select(airport => airport.Code));
        Assert.Equal(2, first.TotalCount);
        Assert.NotNull(first.NextCursor);
    }



    [Fact]
    public async Task ListAirportsAsync_when_the_page_cursor_is_given_reads_from_it()
    {
        var first = await ListAirportsAsync(AppRoles.Viewer, find: null, sort: null, size: 1);
        var referenceData = new ReferenceData(AirportStore());

        var second = await ReferenceDataEndpoints.ListAirportsAsync
        (
            referenceData,
            CallerIn(AppRoles.Viewer),
            find: null,
            after: first.NextCursor,
            before: null,
            sort: null,
            size: 1,
            CancellationToken.None
        );
        var back = await ReferenceDataEndpoints.ListAirportsAsync
        (
            referenceData,
            CallerIn(AppRoles.Viewer),
            find: null,
            after: null,
            before: second.PreviousCursor,
            sort: null,
            size: 1,
            CancellationToken.None
        );

        Assert.Equal(["UVF"], second.Items.Select(airport => airport.Code));
        Assert.Equal(["MBJ"], back.Items.Select(airport => airport.Code));
    }



    [Fact]
    public async Task ListAirportsAsync_when_the_sort_is_unknown_refuses_the_page()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => ListAirportsAsync(AppRoles.Viewer, find: null, sort: "name", size: null));

        Assert.Equal(PageErrors.Malformed, refusal.Code);
    }



    [Fact]
    public async Task ListResortsAsync_when_the_caller_is_an_Admin_tells_the_search_counts()
    {
        var page = await ListResortsAsync(AppRoles.Admin, find: null, sort: null, size: null);

        Assert.Equal([3, 0], page.Items.Select(resort => resort.SearchCount));
    }



    [Fact]
    public async Task ListResortsAsync_when_the_caller_is_an_Editor_hides_the_search_counts()
    {
        var page = await ListResortsAsync(AppRoles.Editor, find: null, sort: null, size: null);

        Assert.Equal(["SGO", "SRB"], page.Items.Select(resort => resort.Code));
        Assert.All(page.Items, resort => Assert.Null(resort.SearchCount));
    }



    [Fact]
    public async Task ListResortsAsync_when_given_find_and_a_page_lists_only_the_matches_of_that_page()
    {
        var found = await ListResortsAsync(AppRoles.Viewer, find: "Royal", sort: null, size: null);
        var first = await ListResortsAsync(AppRoles.Viewer, find: null, sort: "-code", size: 1);

        Assert.Equal(["SRB"], found.Items.Select(resort => resort.Code));
        Assert.Equal(["SRB"], first.Items.Select(resort => resort.Code));
        Assert.Equal(2, first.TotalCount);
        Assert.NotNull(first.NextCursor);
    }



    [Fact]
    public async Task ListResortsAsync_when_the_page_cursor_is_given_reads_from_it()
    {
        var first = await ListResortsAsync(AppRoles.Viewer, find: null, sort: null, size: 1);
        var referenceData = new ReferenceData(ResortStore());

        var second = await ReferenceDataEndpoints.ListResortsAsync
        (
            referenceData,
            CallerIn(AppRoles.Viewer),
            find: null,
            after: first.NextCursor,
            before: null,
            sort: null,
            size: 1,
            CancellationToken.None
        );
        var back = await ReferenceDataEndpoints.ListResortsAsync
        (
            referenceData,
            CallerIn(AppRoles.Viewer),
            find: null,
            after: null,
            before: second.PreviousCursor,
            sort: null,
            size: 1,
            CancellationToken.None
        );

        Assert.Equal(["SRB"], second.Items.Select(resort => resort.Code));
        Assert.Equal(["SGO"], back.Items.Select(resort => resort.Code));
    }



    [Fact]
    public async Task ListResortsAsync_when_the_size_is_below_one_refuses_the_page()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => ListResortsAsync(AppRoles.Viewer, find: null, sort: null, size: 0));

        Assert.Equal(PageErrors.Malformed, refusal.Code);
    }



    [Fact]
    public async Task ListVocabularyAsync_when_given_a_kind_lists_its_values_with_their_age()
    {
        var values = await ReferenceDataEndpoints.ListVocabularyAsync(Vocabulary(), VocabularyKind.RoomView, find: null, after: null, before: null, sort: null, size: null, CancellationToken.None);

        Assert.Equal
        (
            [new VocabularyValueResponse(new Guid("00000000-0000-0000-0000-000000000022"), VocabularyKind.RoomView, "Oceanview", Seen, 2, true, null)],
            values.Items
        );
    }



    [Fact]
    public async Task ListVocabularyAsync_when_given_no_kind_lists_every_vocabulary()
    {
        var values = await ReferenceDataEndpoints.ListVocabularyAsync(Vocabulary(), kind: null, find: null, after: null, before: null, sort: null, size: null, CancellationToken.None);

        Assert.Equal(["Club", "Oceanview"], values.Items.Select(value => value.Value));
        Assert.Equal([false, true], values.Items.Select(value => value.IsStale));
    }



    [Fact]
    public async Task Get_when_the_query_names_a_kind_binds_it_by_name()
    {
        var builder = WebApplication.CreateBuilder();
        builder
            .Services
            .AddSingleton(new ReferenceData(ResortStore()))
            .AddSingleton(Vocabulary())
            .AddSingleton<ICaller>(CallerIn(AppRoles.Viewer));
        await using var app = builder.Build();
        app.MapReferenceData();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.QueryString = new QueryString("?kind=RoomLevel");
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, "/vocabulary", StringComparison.Ordinal));
        await endpoint.RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        Assert.Contains("\"value\":\"Club\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Oceanview", body, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(AppRoles.Admin, true)]
    [InlineData(AppRoles.Editor, false)]
    [InlineData(AppRoles.Viewer, false)]
    [InlineData(AppRoles.Scraper, false)]
    public void SeesSearchCounts_when_given_a_role_answers_whether_it_may_change_reference_data(string role, bool expected)
    {
        Assert.Equal(expected, ReferenceDataEndpoints.SeesSearchCounts(CallerIn(role)));
    }



    [Fact]
    public async Task Get_when_the_query_names_find_and_size_binds_them()
    {
        var builder = WebApplication.CreateBuilder();
        builder
            .Services
            .AddSingleton(new ReferenceData(ResortStore()))
            .AddSingleton(Vocabulary())
            .AddSingleton<ICaller>(CallerIn(AppRoles.Viewer));
        await using var app = builder.Build();
        app.MapReferenceData();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.QueryString = new QueryString("?find=sandals&size=1&sort=-code");
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, "/resorts", StringComparison.Ordinal));
        await endpoint.RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        Assert.Contains("\"code\":\"SRB\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("\"code\":\"SGO\"", body, StringComparison.Ordinal);
    }



    private static Task<Page<AirportResponse>> ListAirportsAsync(string role, string? find, string? sort, int? size)
    {
        return ReferenceDataEndpoints.ListAirportsAsync
        (
            new ReferenceData(AirportStore()),
            CallerIn(role),
            find,
            after: null,
            before: null,
            sort,
            size,
            CancellationToken.None
        );
    }



    private static Task<Page<ResortResponse>> ListResortsAsync(string role, string? find, string? sort, int? size)
    {
        return ReferenceDataEndpoints.ListResortsAsync
        (
            new ReferenceData(ResortStore()),
            CallerIn(role),
            find,
            after: null,
            before: null,
            sort,
            size,
            CancellationToken.None
        );
    }



    private static InMemoryReferenceDataStore AirportStore()
    {
        var store = new InMemoryReferenceDataStore();
        store.Hold(new AirportResponse(new Guid("00000000-0000-0000-0000-000000000002"), "UVF", "Hewanorra", "Vieux Fort", "America/St_Lucia", false, true, Seen, null, 1));
        store.Hold(new AirportResponse(new Guid("00000000-0000-0000-0000-000000000001"), "MBJ", "Montego Bay", "Montego Bay", "America/Jamaica", true, true, Seen, 2, 1));

        return store;
    }



    private static InMemoryReferenceDataStore ResortStore()
    {
        var store = new InMemoryReferenceDataStore();
        store.Hold(new ResortResponse(new Guid("00000000-0000-0000-0000-000000000012"), "SRB", "Sandals Royal Barbados", "Royal Barbados", Brand.Sandals, "Barbados", "BGI", 20, null, Seen, null, 1));
        store.Hold(new ResortResponse(new Guid("00000000-0000-0000-0000-000000000011"), "SGO", "Sandals Grande St. Lucian", null, Brand.Sandals, "St. Lucia", "UVF", null, null, Seen, 3, 1));

        return store;
    }



    private static VocabularyAges Vocabulary()
    {
        var store = new InMemoryVocabularyStore();
        store.Hold(new SeenVocabularyValue(new Guid("00000000-0000-0000-0000-000000000021"), VocabularyKind.RoomLevel, "Club", Seen.AddDays(2)));
        store.Hold(new SeenVocabularyValue(new Guid("00000000-0000-0000-0000-000000000022"), VocabularyKind.RoomView, "Oceanview", Seen));
        store.HoldRun(Seen.AddDays(1));
        store.HoldRun(Seen.AddDays(2));
        var settings = new InMemorySettings();
        settings.Set(VocabularySettings.StaleAfterRuns, 2);

        return new VocabularyAges(store, settings);
    }



    private static TestCaller CallerIn(string role)
    {
        return new TestCaller { Roles = [role] };
    }
}
