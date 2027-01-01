using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /searches</c> and <c>GET /searches/{id}</c> over the real search service and in-memory stores:
/// each caller sees what their roles let them see, and a single search carries its version as an ETag.
/// </summary>
public sealed class SearchEndpointsTests
{
    private const string ListRoute = "/searches";

    private const string GetRoute = "/searches/{id:guid}";

    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };



    public SearchEndpointsTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put(User(Pat));
        _users.Put(User(Kim));
    }



    [Theory]
    [InlineData("/searches", SearchEndpoints.ListOperationId)]
    [InlineData("/searches/{id:guid}", SearchEndpoints.GetOperationId)]
    public async Task MapSearches_when_the_api_is_built_maps_the_route_under_the_prefix_behind_ReadOwn(string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods.Contains("GET", StringComparer.Ordinal)
            );

        Assert.Equal(PermissionPolicies.NameOf(Permissions.ReadOwn), endpoint.Metadata.GetRequiredMetadata<IAuthorizeData>().Policy);
        Assert.Equal(operationId, endpoint.Metadata.GetRequiredMetadata<IEndpointNameMetadata>().EndpointName);
        Assert.Equal(["Searches"], endpoint.Metadata.GetRequiredMetadata<ITagsMetadata>().Tags);
    }



    [Fact]
    public async Task List_when_an_Editor_asks_lists_only_their_own_searches_and_is_not_cached()
    {
        await CreateForAsync(Pat, "Winter");
        await CreateForAsync(Kim, "Spring");

        var httpContext = await CallAsync(ListRoute, string.Empty);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(SearchEndpoints.CacheControl, httpContext.Response.Headers.CacheControl.ToString());
        Assert.Equal(["Winter"], (await PageOf(httpContext)).Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task List_when_an_Admin_names_an_owner_lists_only_that_owners_searches()
    {
        await CreateForAsync(Pat, "Winter");
        await CreateForAsync(Kim, "Spring");
        _caller.Roles = [AppRoles.Admin];

        var httpContext = await CallAsync(ListRoute, $"?ownerId={Kim}");

        Assert.Equal(["Spring"], (await PageOf(httpContext)).Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task List_when_an_Editor_names_another_owner_lists_nothing()
    {
        await CreateForAsync(Kim, "Spring");

        var httpContext = await CallAsync(ListRoute, $"?ownerId={Kim}");

        Assert.Empty((await PageOf(httpContext)).Items);
    }



    [Fact]
    public async Task List_when_given_a_status_and_text_narrows_the_list_by_both()
    {
        var winter = await CreateForAsync(Pat, "Winter");
        await CreateForAsync(Pat, "Winter two");
        await CreateForAsync(Pat, "Summer");
        await ServiceFor(Pat).ActivateAsync(winter.Id, winter.Version, CancellationToken.None);

        var httpContext = await CallAsync(ListRoute, "?status=Draft&find=wint");

        Assert.Equal(["Winter two"], (await PageOf(httpContext)).Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task List_when_given_a_size_and_a_cursor_answers_the_page_asked_for()
    {
        await CreateForAsync(Pat, "Alpha");
        await CreateForAsync(Pat, "Bravo");
        await CreateForAsync(Pat, "Charlie");

        var first = await PageOf(await CallAsync(ListRoute, "?sort=name&size=2"));
        var second = await PageOf(await CallAsync(ListRoute, $"?sort=name&size=2&after={Uri.EscapeDataString(first.NextCursor!)}"));
        var back = await PageOf(await CallAsync(ListRoute, $"?sort=name&size=2&before={Uri.EscapeDataString(second.PreviousCursor!)}"));

        Assert.Equal(["Alpha", "Bravo"], first.Items.Select(search => search.Definition.Name));
        Assert.Equal(["Charlie"], second.Items.Select(search => search.Definition.Name));
        Assert.Equal(["Alpha", "Bravo"], back.Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task Get_when_the_search_is_the_callers_answers_it_with_its_version_as_a_strong_ETag()
    {
        var winter = await CreateForAsync(Pat, "Winter");

        var httpContext = await CallAsync(GetRoute, string.Empty, winter.Id);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal($"\"{winter.Version}\"", httpContext.Response.Headers.ETag.ToString());
        Assert.Equal(SearchEndpoints.CacheControl, httpContext.Response.Headers.CacheControl.ToString());
        Assert.Equal(Summary(winter), Summary(await ReadAsync(httpContext, ContractsJson.Default.SearchResponse)));
    }



    [Theory]
    [InlineData("\"{0}\"")]
    [InlineData("W/\"{0}\"")]
    [InlineData("\"999\", \"{0}\"")]
    [InlineData("*")]
    public async Task Get_when_If_None_Match_names_the_current_version_answers_304_with_no_body(string ifNoneMatch)
    {
        var winter = await CreateForAsync(Pat, "Winter");

        var httpContext = await CallAsync
        (
            GetRoute,
            string.Empty,
            winter.Id,
            string.Format(System.Globalization.CultureInfo.InvariantCulture, ifNoneMatch, winter.Version)
        );

        Assert.Equal(StatusCodes.Status304NotModified, httpContext.Response.StatusCode);
        Assert.Equal($"\"{winter.Version}\"", httpContext.Response.Headers.ETag.ToString());
        Assert.Equal(0, httpContext.Response.Body.Length);
    }



    [Fact]
    public async Task Get_when_If_None_Match_names_another_version_answers_the_search()
    {
        var winter = await CreateForAsync(Pat, "Winter");

        var httpContext = await CallAsync(GetRoute, string.Empty, winter.Id, "\"999\"");

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(Summary(winter), Summary(await ReadAsync(httpContext, ContractsJson.Default.SearchResponse)));
    }



    [Fact]
    public async Task Get_when_the_search_is_another_owners_refuses_an_Editor_as_not_found()
    {
        var spring = await CreateForAsync(Kim, "Spring");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => CallAsync(GetRoute, string.Empty, spring.Id));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task Get_when_the_search_is_another_owners_answers_an_Admin()
    {
        var spring = await CreateForAsync(Kim, "Spring");
        _caller.Roles = [AppRoles.Admin];

        var httpContext = await CallAsync(GetRoute, string.Empty, spring.Id);

        Assert.Equal(Summary(spring), Summary(await ReadAsync(httpContext, ContractsJson.Default.SearchResponse)));
    }



    private async Task<DefaultHttpContext> CallAsync(string route, string query, Guid? id = null, string? ifNoneMatch = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.Configure<JsonOptions>(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ContractsJson.Default));
        builder.Services.AddSingleton<ISearchService>(ServiceFor(_caller));
        await using var app = builder.Build();
        app.MapSearches();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal));
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.QueryString = new QueryString(query);
        httpContext.Response.Body = new MemoryStream();

        if (id is { } value)
        {
            httpContext.Request.RouteValues["id"] = value.ToString();
        }

        if (ifNoneMatch is not null)
        {
            httpContext.Request.Headers.IfNoneMatch = ifNoneMatch;
        }

        await endpoint.RequestDelegate!(httpContext);

        return httpContext;
    }



    private static Task<Page<SearchResponse>> PageOf(HttpContext httpContext)
    {
        return ReadAsync(httpContext, ContractsJson.Default.PageSearchResponse);
    }



    private static async Task<T> ReadAsync<T>(HttpContext httpContext, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type)
    {
        httpContext.Response.Body.Position = 0;

        return (await JsonSerializer.DeserializeAsync(httpContext.Response.Body, type, httpContext.RequestAborted))!;
    }



    private static (Guid Id, Guid OwnerId, SearchStatus Status, long Version, string Name) Summary(SearchResponse search)
    {
        return (search.Id, search.OwnerId, search.Status, search.Version, search.Definition.Name);
    }



    private Task<SearchResponse> CreateForAsync(Guid owner, string name)
    {
        return ServiceFor(owner).CreateAsync(Complete(name), ownerId: null, CancellationToken.None);
    }



    private SearchService ServiceFor(Guid owner)
    {
        return ServiceFor(new TestCaller { PersonId = owner, Roles = [AppRoles.Editor] });
    }



    private SearchService ServiceFor(ICaller caller)
    {
        return new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            caller
        );
    }



    private static SearchDefinition Complete(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
        };
    }



    private static StoredUser User(Guid oid)
    {
        return new StoredUser
        {
            Oid = oid,
            DisplayName = "Example",
            Email = "someone@example.com",
            Role = UserRole.Editor,
            LastSeenUtc = TestClock.DefaultStart,
            DisclaimerVersionAccepted = Terms.CurrentVersion,
            DefaultAdultCount = 2,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
