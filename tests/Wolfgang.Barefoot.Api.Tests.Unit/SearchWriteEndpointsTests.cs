using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /searches</c> and <c>PUT /searches/{id}</c> (Barefoot#65, #70): the handlers over the real
/// <see cref="SearchService"/>, with the stores in memory.
/// </summary>
public sealed class SearchWriteEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly SearchService _searches;



    public SearchWriteEndpointsTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put(User(Pat));
        _searches = new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] }
        );
    }



    [Theory]
    [InlineData("POST", "/searches", SearchWriteEndpoints.CreateOperationId)]
    [InlineData("PUT", "/searches/{id:guid}", SearchWriteEndpoints.UpdateOperationId)]
    public async Task MapSearchWrites_when_the_api_is_built_maps_the_route_for_EditOwnSearches(string method, string route, string operationId)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app, method, route);

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([SearchWriteEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.EditOwnSearches)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.False(string.IsNullOrWhiteSpace(endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary));
    }



    [Theory]
    [InlineData("POST", "/searches", new[] { 400, 401, 403, 404, 409, 422, 503 })]
    [InlineData("PUT", "/searches/{id:guid}", new[] { 400, 401, 403, 404, 409, 412, 422, 428, 503 })]
    public async Task MapSearchWrites_when_the_api_is_built_lists_each_problem_status_of_the_route(string method, string route, int[] statuses)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var problems = RouteOf(app, method, route)
            .Metadata
            .GetOrderedMetadata<IProducesResponseTypeMetadata>()
            .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
            .Select(produces => produces.StatusCode)
            .Order();

        Assert.Equal(statuses, problems);
    }



    [Fact]
    public async Task CreateAsync_when_the_definition_is_valid_answers_201_with_the_Draft_its_address_and_its_tag()
    {
        var httpContext = new DefaultHttpContext();

        var created = await SearchWriteEndpoints.CreateAsync(Complete("Winter"), _searches, httpContext, CancellationToken.None);

        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal(Pat, created.Value!.OwnerId);
        Assert.Equal(SearchStatus.Draft, created.Value.Status);
        Assert.Equal($"/api/v0/searches/{created.Value.Id}", created.Location);
        Assert.Equal(EntityTag.Of(created.Value.Version), httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task CreateAsync_when_the_definition_breaks_a_rule_refuses_with_the_validators_code()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchWriteEndpoints.CreateAsync(Complete("Winter") with { NightCount = -1 }, _searches, new DefaultHttpContext(), CancellationToken.None)
        );

        Assert.Same(SearchErrors.NightsNotPositive, refused.Code);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, refused.Code.Status);
    }



    [Fact]
    public async Task UpdateAsync_when_If_Match_names_the_version_answers_200_with_the_search_and_its_new_tag()
    {
        var created = await _searches.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);
        var httpContext = new DefaultHttpContext();

        var updated = await SearchWriteEndpoints.UpdateAsync
        (
            created.Id,
            EntityTag.Of(created.Version),
            Complete("Spring"),
            _searches,
            httpContext,
            CancellationToken.None
        );

        Assert.Equal(StatusCodes.Status200OK, updated.StatusCode);
        Assert.Equal("Spring", updated.Value!.Definition.Name);
        Assert.NotEqual(created.Version, updated.Value.Version);
        Assert.Equal(EntityTag.Of(updated.Value.Version), httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_breaks_a_rule_refuses_with_the_validators_code()
    {
        var created = await _searches.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchWriteEndpoints.UpdateAsync
            (
                created.Id,
                EntityTag.Of(created.Version),
                Complete("Winter") with { AdultCount = -2 },
                _searches,
                new DefaultHttpContext(),
                CancellationToken.None
            )
        );

        Assert.Same(SearchErrors.AdultsNotPositive, refused.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_If_Match_names_another_version_refuses_as_precondition_failed()
    {
        var created = await _searches.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchWriteEndpoints.UpdateAsync
            (
                created.Id,
                EntityTag.Of(created.Version + 1),
                Complete("Spring"),
                _searches,
                new DefaultHttpContext(),
                CancellationToken.None
            )
        );

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("*")]
    [InlineData(" * ")]
    public void VersionOf_when_no_tag_is_named_refuses_as_precondition_required(string? ifMatch)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => SearchWriteEndpoints.VersionOf(ifMatch));

        Assert.Same(PreconditionErrors.Required, refused.Code);
    }



    [Theory]
    [InlineData("W/\"3\"")]
    [InlineData("3")]
    [InlineData("\"3\", \"4\"")]
    public void VersionOf_when_the_tag_is_not_one_of_ours_refuses_as_precondition_failed(string ifMatch)
    {
        var refused = Assert.Throws<ErrorCodeException>(() => SearchWriteEndpoints.VersionOf(ifMatch));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Fact]
    public void VersionOf_when_the_tag_is_one_of_ours_returns_its_version()
    {
        Assert.Equal(7, SearchWriteEndpoints.VersionOf("\"7\""));
    }



    private static RouteEndpoint RouteOf(IEndpointRouteBuilder app, string method, string route)
    {
        return app
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method)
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
