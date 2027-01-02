using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Activate, deactivate and delete a search through the endpoints' handlers, over the real
/// <see cref="SearchService"/> and searches held in memory.
/// </summary>
public sealed class SearchLifecycleEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly InMemorySettings _settings = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly SearchService _service;



    public SearchLifecycleEndpointsTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put(User(Pat));
        _users.Put(User(Kim));
        _service = new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), _settings, TestClock.Create()),
            _caller
        );
    }



    [Theory]
    [InlineData("POST", "/searches/{id:guid}/activate", SearchLifecycleEndpoints.ActivateOperationId)]
    [InlineData("POST", "/searches/{id:guid}/deactivate", SearchLifecycleEndpoints.DeactivateOperationId)]
    [InlineData("DELETE", "/searches/{id:guid}", SearchLifecycleEndpoints.DeleteOperationId)]
    public async Task MapSearchLifecycle_when_the_api_is_built_maps_each_route_for_those_who_edit_searches(string method, string route, string operationId)
    {
        await using var app = ApiHost.Create([]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single
            (
                candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal)
                    && candidate.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method)
            );

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Searches"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.EditOwnSearches)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
    }



    [Fact]
    public async Task ActivateAsync_when_the_tag_is_current_makes_the_search_Active_and_tags_the_answer()
    {
        var draft = await CreateAsync("Winter");
        var response = new DefaultHttpContext().Response;

        var answer = await SearchLifecycleEndpoints.ActivateAsync(draft.Id, EntityTag.Of(draft.Version), _service, response, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, answer.Value!.Status);
        Assert.Equal(EntityTag.Of(draft.Version + 1), response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task ActivateAsync_when_the_owner_is_at_the_limit_refuses_with_active_limit_reached()
    {
        _settings.Set(RunSettings.MaxActiveSearchesPerUser, 1);
        var first = await CreateAsync("Winter");
        await SearchLifecycleEndpoints.ActivateAsync(first.Id, EntityTag.Of(first.Version), _service, new DefaultHttpContext().Response, CancellationToken.None);
        var second = await CreateAsync("Summer");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.ActivateAsync(second.Id, EntityTag.Of(second.Version), _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.ActiveLimitReached, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_the_tag_is_stale_refuses_with_precondition_failed()
    {
        var draft = await CreateAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.ActivateAsync(draft.Id, EntityTag.Of(draft.Version + 1), _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_no_tag_is_sent_refuses_with_precondition_required_and_changes_nothing()
    {
        var draft = await CreateAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.ActivateAsync(draft.Id, null, _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Required, refused.Code);
        Assert.Equal(SearchStatus.Draft, (await _service.GetAsync(draft.Id, CancellationToken.None)).Status);
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_another_owners_refuses_as_not_found()
    {
        _caller.PersonId = Kim;
        var kims = await CreateAsync("Winter");
        _caller.PersonId = Pat;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.ActivateAsync(kims.Id, EntityTag.Of(kims.Version), _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_Active_makes_it_Inactive_and_tags_the_answer()
    {
        var active = await ActiveAsync("Winter");
        var response = new DefaultHttpContext().Response;

        var answer = await SearchLifecycleEndpoints.DeactivateAsync(active.Id, EntityTag.Of(active.Version), _service, response, CancellationToken.None);

        Assert.Equal(SearchStatus.Inactive, answer.Value!.Status);
        Assert.Equal(EntityTag.Of(active.Version + 1), response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_a_Draft_refuses_with_status_conflict()
    {
        var draft = await CreateAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.DeactivateAsync(draft.Id, EntityTag.Of(draft.Version), _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.StatusConflict, refused.Code);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_tag_is_star_refuses_with_precondition_required()
    {
        var active = await ActiveAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.DeactivateAsync(active.Id, "*", _service, new DefaultHttpContext().Response, CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Required, refused.Code);
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_a_Draft_that_never_ran_deletes_it()
    {
        var draft = await CreateAsync("Winter");

        var answer = await SearchLifecycleEndpoints.DeleteAsync(draft.Id, EntityTag.Of(draft.Version), _service, CancellationToken.None);

        Assert.Equal(StatusCodes.Status204NoContent, answer.StatusCode);
        var gone = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(draft.Id, CancellationToken.None));
        Assert.Same(SearchStateErrors.NotFound, gone.Code);
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_Active_refuses_with_not_deletable()
    {
        var active = await ActiveAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.DeleteAsync(active.Id, EntityTag.Of(active.Version), _service, CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.NotDeletable, refused.Code);
    }



    [Fact]
    public async Task DeleteAsync_when_the_tag_is_not_a_tag_refuses_with_precondition_failed_and_keeps_the_search()
    {
        var draft = await CreateAsync("Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => SearchLifecycleEndpoints.DeleteAsync(draft.Id, "W/\"1\"", _service, CancellationToken.None)
        );

        Assert.Same(PreconditionErrors.Failed, refused.Code);
        Assert.Equal(draft.Id, (await _service.GetAsync(draft.Id, CancellationToken.None)).Id);
    }



    private Task<SearchResponse> CreateAsync(string name)
    {
        return _service.CreateAsync(Complete(name), ownerId: null, CancellationToken.None);
    }



    private async Task<SearchResponse> ActiveAsync(string name)
    {
        var draft = await CreateAsync(name);

        return await _service.ActivateAsync(draft.Id, draft.Version, CancellationToken.None);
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
