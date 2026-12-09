using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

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
        app.MapGet("/guarded", () => Results.Ok()).RequireAuthorization("a policy");
        app.MapGroup("/group").RequireAuthorization().MapGet("/inside", () => Results.Ok());

        Assert.Equal
        (
            ["ANY /any-method", "GET /open", "POST /also-open"],
            EndpointAccess.UndeclaredIn(app)
        );
    }



    [Fact]
    public void UndeclaredIn_when_given_no_application_throws()
    {
        Assert.Throws<ArgumentNullException>("routes", () => EndpointAccess.UndeclaredIn(null!));
    }
}
