using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

public sealed class PermissionPoliciesTests
{
    [Fact]
    public void NameOf_when_given_a_permission_prefixes_its_name()
    {
        Assert.Equal("permission:settings.manage", PermissionPolicies.NameOf(Permissions.ManageSettings));
    }



    [Fact]
    public void NameOf_when_given_no_permission_throws()
    {
        Assert.Throws<ArgumentNullException>("permission", () => PermissionPolicies.NameOf(null!));
    }



    [Fact]
    public void AddPermissionPolicies_when_called_adds_a_signed_in_policy_for_every_permission()
    {
        var options = new AuthorizationOptions();

        options.AddPermissionPolicies();

        Assert.All
        (
            Permissions.All,
            permission =>
            {
                var policy = options.GetPolicy(PermissionPolicies.NameOf(permission));

                Assert.NotNull(policy);
                Assert.Collection
                (
                    policy.Requirements,
                    requirement => Assert.IsType<DenyAnonymousAuthorizationRequirement>(requirement),
                    requirement => Assert.Same(permission, Assert.IsType<PermissionRequirement>(requirement).Permission)
                );
            }
        );
    }



    [Fact]
    public void AddPermissionPolicies_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => PermissionPolicies.AddPermissionPolicies(null!));
    }



    [Fact]
    public async Task RequirePermission_when_called_asks_for_the_policy_of_the_permission()
    {
        await using var app = WebApplication.CreateBuilder().Build();

        var endpoint = app.MapGet("/probe", () => Results.Ok());

        Assert.Same(endpoint, endpoint.RequirePermission(Permissions.ReadRuns));
        Assert.Equal
        (
            PermissionPolicies.NameOf(Permissions.ReadRuns),
            Assert.Single(EndpointsOf(app)).Metadata.GetRequiredMetadata<IAuthorizeData>().Policy
        );
    }



    [Fact]
    public void RequirePermission_when_given_no_builder_throws()
    {
        Assert.Throws<ArgumentNullException>("builder", () => PermissionPolicies.RequirePermission<IEndpointConventionBuilder>(null!, Permissions.ReadOwn));
    }



    [Fact]
    public async Task RequirePermission_when_given_no_permission_throws()
    {
        await using var app = WebApplication.CreateBuilder().Build();

        var endpoint = app.MapGet("/probe", () => Results.Ok());

        Assert.Throws<ArgumentNullException>("permission", () => endpoint.RequirePermission(null!));
    }



    private static IEnumerable<Endpoint> EndpointsOf(WebApplication app)
    {
        return ((Microsoft.AspNetCore.Routing.IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints);
    }
}
