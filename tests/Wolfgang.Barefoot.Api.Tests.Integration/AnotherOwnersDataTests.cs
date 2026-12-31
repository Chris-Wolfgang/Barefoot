using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// Across the whole API, nothing an Editor can call tells them another owner exists (Barefoot#60): a
/// route that names another owner's row answers exactly as it answers an id no row has, and every list
/// reads the same after another owner's data arrives as before.
/// </summary>
public sealed class AnotherOwnersDataTests : IClassFixture<AnotherOwnersData>
{
    private readonly AnotherOwnersData _data;



    public AnotherOwnersDataTests(AnotherOwnersData data)
    {
        _data = data;
        _data.AsEditor();
    }



    public static TheoryData<string> ByIdRoutes => new(OwnerScopedRoutes.ById.Keys);



    public static TheoryData<string> ByIdReadRoutes => new(OwnerScopedRoutes.ById.Keys.Where(route => route.StartsWith("GET ", StringComparison.Ordinal)));



    public static TheoryData<string> ListRoutes => new(OwnerScopedRoutes.Lists.Keys);



    [Theory]
    [MemberData(nameof(ByIdRoutes))]
    public async Task Call_when_the_id_is_another_owners_answers_an_Editor_as_for_an_unknown_id(string route)
    {
        var owned = OwnerScopedRoutes.ById[route];
        var ownedId = owned.Owned(_data);
        var unknownId = Guid.NewGuid();

        using var unknownRequest = owned.Request(unknownId, _data);
        using var ownedRequest = owned.Request(ownedId, _data);
        var forUnknown = await _data.AnswerAsync(unknownRequest, unknownId);
        var forOwned = await _data.AnswerAsync(ownedRequest, ownedId);

        Assert.StartsWith("404 application/problem+json ", forUnknown, StringComparison.Ordinal);

        // A request no route answers is also a 404, so the route must have answered it, not the host.
        Assert.DoesNotContain(GeneralErrors.NoSuchRoute.Name, forUnknown, StringComparison.Ordinal);
        Assert.Equal(forUnknown, forOwned);
    }



    [Theory]
    [MemberData(nameof(ByIdReadRoutes))]
    public async Task Call_when_the_owner_asks_for_its_own_row_finds_it(string route)
    {
        var owned = OwnerScopedRoutes.ById[route];
        var ownedId = owned.Owned(_data);
        _data.AsOwner();

        using var request = owned.Request(ownedId, _data);
        var answer = await _data.AnswerAsync(request, ownedId);

        Assert.StartsWith("200 application/json ", answer, StringComparison.Ordinal);
    }



    [Theory]
    [MemberData(nameof(ListRoutes))]
    public async Task List_when_another_owner_has_data_answers_an_Editor_as_before_it_had_any(string route)
    {
        var now = await _data.ReadListsAsync();

        Assert.Equal(_data.ListsBefore[route], now[route]);
    }



    [Fact]
    public void Routes_when_an_Editor_may_call_one_each_is_sorted_here()
    {
        var editorPolicies = RolePermissions
            .Of(AppRoles.Editor)
            .Select(PermissionPolicies.NameOf)
            .ToHashSet(StringComparer.Ordinal);

        var reachable = _data
            .Factory
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(data => editorPolicies.Contains(data.Policy ?? string.Empty)))
            .Select(endpoint => $"{string.Join(',', endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods)} {endpoint.RoutePattern.RawText}")
            .Order(StringComparer.Ordinal);

        var sorted = OwnerScopedRoutes
            .ById
            .Keys
            .Concat(OwnerScopedRoutes.Lists.Keys)
            .Concat(OwnerScopedRoutes.Unowned.Keys)
            .Order(StringComparer.Ordinal);

        Assert.Equal(sorted, reachable);
    }
}
