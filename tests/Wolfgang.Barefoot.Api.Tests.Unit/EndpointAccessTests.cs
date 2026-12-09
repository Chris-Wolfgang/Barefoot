using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// Every endpoint of the API declares a permission or says why it is anonymous (Barefoot#61). The
/// rule is proved on the API itself and, as a positive control, on an application built to break it.
/// </summary>
public sealed class EndpointAccessTests
{
    [Fact]
    public async Task UndeclaredIn_when_the_api_is_read_reports_nothing()
    {
        await using var app = ApiHost.Create([]);

        Assert.Empty(EndpointAccess.UndeclaredIn(app));
    }



    [Fact]
    public async Task UndeclaredIn_when_endpoints_declare_neither_reports_each_with_its_methods_and_route()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        app.MapGet("/open", () => Results.Ok());
        app.MapPost("/also-open", () => Results.Ok());
        app.Map("/any-method", () => Results.Ok());
        app.MapGet("/public", () => Results.Ok()).AllowAnonymous();
        app.MapGet("/permitted", () => Results.Ok()).RequirePermission(Permissions.ReadOwn);
        app.MapGroup("/group").RequirePermission(Permissions.ReadOwn).MapGet("/inside", () => Results.Ok());

        Assert.Equal
        (
            ["ANY /any-method", "GET /open", "POST /also-open"],
            EndpointAccess.UndeclaredIn(app)
        );
    }



    [Fact]
    public async Task UndeclaredIn_when_endpoints_name_other_authorization_reports_each()
    {
        await using var app = WebApplication.CreateBuilder().Build();
        app.MapGet("/bare", () => Results.Ok()).RequireAuthorization();
        app.MapGet("/other-policy", () => Results.Ok()).RequireAuthorization("a policy");
        app.MapGet("/role", () => Results.Ok()).RequireAuthorization(new AuthorizeAttribute(PermissionPolicies.NameOf(Permissions.ReadOwn)) { Roles = AppRoles.Admin });
        app.MapGet("/scheme", () => Results.Ok()).RequireAuthorization(new AuthorizeAttribute(PermissionPolicies.NameOf(Permissions.ReadOwn)) { AuthenticationSchemes = "Other" });
        app.MapGet("/role-too", () => Results.Ok()).RequirePermission(Permissions.ReadOwn).RequireAuthorization(new AuthorizeAttribute { Roles = AppRoles.Admin });

        Assert.Equal
        (
            ["GET /bare", "GET /other-policy", "GET /role", "GET /role-too", "GET /scheme"],
            EndpointAccess.UndeclaredIn(app)
        );
    }



    [Fact]
    public void UndeclaredIn_when_given_no_application_throws()
    {
        Assert.Throws<ArgumentNullException>("routes", () => EndpointAccess.UndeclaredIn(null!));
    }
}
