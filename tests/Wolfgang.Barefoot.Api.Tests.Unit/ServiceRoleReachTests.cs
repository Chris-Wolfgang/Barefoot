using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The two service roles reach exactly the routes they need and nothing else (Barefoot#62, ADR 0005).
/// Every mapped endpoint of the real API host is walked; a route is reachable by a role when it
/// declares permission policies and the role holds every one of them. A new route, or a permission
/// change, that widens what <see cref="AppRoles.Scraper"/> or <see cref="AppRoles.DigestSender"/>
/// can call fails here with the route named. Anonymous routes (the probes and the version) are open
/// to every caller and are not counted.
/// </summary>
public sealed class ServiceRoleReachTests
{
    private const string Base = "/api/v0";

    private static readonly string[] OutOfBoundsFamilies =
    [
        "GET /digests",
        "/searches",
        "/results",
        "/users",
        "/settings",
    ];



    [Fact]
    public async Task ReachableBy_when_the_role_is_Scraper_is_exactly_the_run_and_catalog_routes()
    {
        await using var app = ApiHost.Create([]);

        AssertExactly
        (
            AppRoles.Scraper,
            [
                "POST /api/v0/catalog/airports",
                "POST /api/v0/catalog/resorts",
                "POST /api/v0/runs",
                "POST /api/v0/runs/resume",
                "POST /api/v0/runs/{id:guid}/abort",
                "POST /api/v0/runs/{id:guid}/finish",
                "POST /api/v0/runs/{id:guid}/flight-sets/claim",
                "POST /api/v0/runs/{id:guid}/flight-sets/{flightSetId:guid}/result",
                "POST /api/v0/runs/{id:guid}/requests/claim",
                "POST /api/v0/runs/{id:guid}/requests/{requestId:guid}/result",
                "POST /api/v0/runs/{id:guid}/searches/{searchId:guid}/complete",
            ],
            ReachableBy(app, AppRoles.Scraper)
        );
    }



    [Fact]
    public async Task ReachableBy_when_the_role_is_DigestSender_is_exactly_the_digest_send_route()
    {
        await using var app = ApiHost.Create([]);

        AssertExactly
        (
            AppRoles.DigestSender,
            [
                "POST /api/v0/runs/{id:guid}/digests/send",
            ],
            ReachableBy(app, AppRoles.DigestSender)
        );
    }



    [Theory]
    [InlineData("GET /digests")]
    [InlineData("/searches")]
    [InlineData("/results")]
    [InlineData("/users")]
    [InlineData("/settings")]
    public async Task ReachableBy_when_the_role_is_Admin_reaches_each_out_of_bounds_family(string family)
    {
        await using var app = ApiHost.Create([]);

        Assert.Contains
        (
            ReachableBy(app, AppRoles.Admin),
            route => IsIn(route, family)
        );
    }



    [Theory]
    [InlineData(AppRoles.Scraper)]
    [InlineData(AppRoles.DigestSender)]
    public async Task ReachableBy_when_the_role_is_a_service_includes_no_searches_results_digest_list_users_or_settings_route(string role)
    {
        await using var app = ApiHost.Create([]);

        var reached = ReachableBy(app, role)
            .Where(IsOutOfBounds)
            .ToList();

        Assert.True
        (
            reached.Count == 0,
            $"{role} can call routes it must not: {string.Join(", ", reached)}"
        );
    }



    [Theory]
    [InlineData(AppRoles.Scraper)]
    [InlineData(AppRoles.DigestSender)]
    public void Of_when_the_role_is_a_service_holds_no_admin_users_or_settings_permission(string role)
    {
        var held = RolePermissions.Of(role);

        Assert.DoesNotContain(Permissions.ManageSettings, held);
        Assert.DoesNotContain(Permissions.ManageUsers, held);
        Assert.DoesNotContain(Permissions.ManageAnyUser, held);
        Assert.DoesNotContain(Permissions.ReadOwn, held);
    }



    [Fact]
    public async Task ReachableBy_when_the_role_is_Admin_includes_every_permissioned_route()
    {
        await using var app = ApiHost.Create([]);

        var permissioned = RouteEndpoints(app)
            .Where(endpoint => PoliciesOf(endpoint) is { Count: > 0 })
            .Select(Name)
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(permissioned);
        Assert.Equal
        (
            permissioned,
            ReachableBy(app, AppRoles.Admin)
        );
    }



    private static void AssertExactly(string role, IReadOnlyList<string> expected, IReadOnlyList<string> actual)
    {
        var extra = actual
            .Except(expected, StringComparer.Ordinal)
            .ToList();
        var missing = expected
            .Except(actual, StringComparer.Ordinal)
            .ToList();

        Assert.True
        (
            extra.Count == 0,
            $"{role} can now call routes it is not pinned to: {string.Join(", ", extra)}"
        );
        Assert.True
        (
            missing.Count == 0,
            $"{role} can no longer call routes it is pinned to: {string.Join(", ", missing)}"
        );
    }



    private static bool IsOutOfBounds(string route)
    {
        return OutOfBoundsFamilies.Any(family => IsIn(route, family));
    }



    private static bool IsIn(string route, string family)
    {
        var space = route.IndexOf(' ', StringComparison.Ordinal);
        var methods = route[..space];
        var pattern = route[(space + 1)..];

        if (family.Contains(' ', StringComparison.Ordinal))
        {
            var familySpace = family.IndexOf(' ', StringComparison.Ordinal);

            return methods.Split(',').Contains(family[..familySpace], StringComparer.Ordinal)
                && string.Equals(pattern, Base + family[(familySpace + 1)..], StringComparison.Ordinal);
        }

        var prefix = Base + family;

        return string.Equals(pattern, prefix, StringComparison.Ordinal)
            || pattern.StartsWith(prefix + "/", StringComparison.Ordinal);
    }



    private static List<string> ReachableBy(IEndpointRouteBuilder routes, string role)
    {
        var held = RolePermissions.Of(role);

        return RouteEndpoints(routes)
            .Where(endpoint => PoliciesOf(endpoint) is { Count: > 0 } policies && policies.All(held.Contains))
            .Select(Name)
            .Order(StringComparer.Ordinal)
            .ToList();
    }



    private static IEnumerable<RouteEndpoint> RouteEndpoints(IEndpointRouteBuilder routes)
    {
        return routes
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null);
    }



    private static List<Permission> PoliciesOf(RouteEndpoint endpoint)
    {
        return endpoint
            .Metadata
            .GetOrderedMetadata<IAuthorizeData>()
            .Select(data => Permissions.All.Single(permission => string.Equals(PermissionPolicies.NameOf(permission), data.Policy, StringComparison.Ordinal)))
            .ToList();
    }



    private static string Name(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [];

        return $"{(methods.Count == 0 ? "ANY" : string.Join(',', methods))} {endpoint.RoutePattern.RawText}";
    }
}
