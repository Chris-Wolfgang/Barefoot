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
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>POST /users/{userId}/searches</c>: an Admin creates a search owned by someone else
/// (Barefoot#121), over the real <see cref="SearchService"/> with the stores in memory.
/// </summary>
public sealed class SearchForOwnerEndpointsTests
{
    private const string Route = "/users/{userId:guid}/searches";

    private static readonly Guid Admin = Guid.Parse("77000000-0000-4000-8000-000000000001");

    private static readonly Guid Viewer = Guid.Parse("77000000-0000-4000-8000-000000000002");

    private static readonly Guid Newcomer = Guid.Parse("77000000-0000-4000-8000-000000000003");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly DefaultHttpContext _httpContext = new();

    private readonly SearchService _searches;



    public SearchForOwnerEndpointsTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put(User(Admin, UserRole.Admin, Terms.CurrentVersion));
        _users.Put(User(Viewer, UserRole.Viewer, Terms.CurrentVersion));
        _users.Put(User(Newcomer, UserRole.Viewer, acceptedTerms: null));
        _searches = new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            new TestCaller { PersonId = Admin, Roles = [AppRoles.Admin] }
        );
    }



    [Fact]
    public async Task MapSearchesForOwners_when_the_api_is_built_maps_the_route_for_ManageAnyUser_with_its_summary_and_problems()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + Route, StringComparison.Ordinal));

        Assert.Equal(["POST"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
        Assert.Equal(SearchForOwnerEndpoints.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal([SearchWriteEndpoints.Tag], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal
        (
            "Creates a search owned by the user, as a Draft. The user must have signed in and accepted the terms.",
            endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()!.Summary
        );
        Assert.Equal
        (
            [PermissionPolicies.NameOf(Permissions.ManageAnyUser)],
            endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy)
        );
        Assert.Equal
        (
            [400, 401, 403, 404, 409, 422, 503],
            endpoint
                .Metadata
                .GetOrderedMetadata<IProducesResponseTypeMetadata>()
                .Where(produces => produces.Type == typeof(ProblemResponse) && produces.ContentTypes.Contains(ProblemWriter.ContentType))
                .Select(produces => produces.StatusCode)
                .Order()
        );
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_accepted_the_terms_creates_their_Draft_and_answers_201_with_its_address_and_tag()
    {
        var result = await SearchForOwnerEndpoints.CreateAsync(Viewer, Definition(), _searches, _httpContext, CancellationToken.None);

        var created = result.Value!;
        Assert.Equal(Viewer, created.OwnerId);
        Assert.Equal(SearchStatus.Draft, created.Status);
        Assert.Equal(SearchWriteEndpoints.LocationOf(created.Id), result.Location);
        Assert.Equal($"\"{created.Version}\"", _httpContext.Response.Headers.ETag.ToString());
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_has_not_accepted_the_terms_is_refused()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => SearchForOwnerEndpoints.CreateAsync(Newcomer, Definition(), _searches, _httpContext, CancellationToken.None));

        Assert.Same(SearchStateErrors.OwnerCannotOwn, refusal.Code);
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_never_signed_in_is_refused_with_not_found()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => SearchForOwnerEndpoints.CreateAsync(Guid.Empty, Definition(), _searches, _httpContext, CancellationToken.None));

        Assert.Same(UserErrors.NotFound, refusal.Code);
    }



    [Fact]
    public async Task CreateAsync_when_the_body_is_missing_is_refused_as_malformed()
    {
        var refusal = await Assert.ThrowsAsync<ErrorCodeException>(() => SearchForOwnerEndpoints.CreateAsync(Viewer, null, _searches, _httpContext, CancellationToken.None));

        Assert.Same(GeneralErrors.Malformed, refusal.Code);
    }



    [Fact]
    public async Task CreateAsync_when_given_no_service_or_context_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("searches", () => SearchForOwnerEndpoints.CreateAsync(Viewer, Definition(), null!, _httpContext, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("httpContext", () => SearchForOwnerEndpoints.CreateAsync(Viewer, Definition(), _searches, null!, CancellationToken.None));
    }



    private static SearchDefinition Definition()
    {
        return new SearchDefinition
        {
            Name = "Winter week",
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
        };
    }



    private static StoredUser User(Guid oid, UserRole role, int? acceptedTerms)
    {
        return new StoredUser
        {
            Oid = oid,
            DisplayName = "Example",
            Email = "someone@example.com",
            Role = role,
            LastSeenUtc = TestClock.DefaultStart,
            DisclaimerVersionAccepted = acceptedTerms,
            DefaultAdultCount = 2,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
