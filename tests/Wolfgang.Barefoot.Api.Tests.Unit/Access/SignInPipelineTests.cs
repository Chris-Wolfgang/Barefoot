using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// The host as <see cref="ApiHost.Create"/> builds it, with a probe endpoint mapped on it: who a request
/// is signed in as, and the problem details of <c>401</c> and <c>403</c> (ADR 0005: the API never
/// redirects).
/// </summary>
/// <remarks>
/// The pipeline is run in memory, where nothing routes: each call stands in for routing by setting the
/// probe as the request's endpoint, and the pipeline ends by running it. It also hands the request to
/// <see cref="IHttpContextAccessor"/>, as the server does for a request it serves.
/// </remarks>
public sealed class SignInPipelineTests
{
    private const string Probe = "/probe";



    [Fact]
    public async Task Create_when_the_mode_is_not_set_answers_a_guarded_endpoint_with_the_problem_of_401()
    {
        await using var app = ApiHost.Create([]);
        app.MapGet(Probe, () => Results.Ok()).RequireAuthorization();

        var httpContext = await CallAsync(app);

        Assert.Equal(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NotSignedIn, ProblemExceptionHandler.TraceIdOf(httpContext)),
            await ProblemBody.ReadAsync(httpContext)
        );
    }



    [Fact]
    public async Task Create_when_the_mode_is_Local_signs_the_request_in_as_the_Unassigned_Admin_by_name()
    {
        await using var app = ApiHost.Create(LocalInDevelopment);
        app.MapGet(Probe, (ICaller caller, ICallerIdentity identity) => Results.Text($"{caller.PersonId}|{string.Join(',', caller.Roles)}|{identity.DisplayName}|{identity.Email}")).RequireAuthorization();

        var httpContext = await CallAsync(app);
        httpContext.Response.Body.Position = 0;
        using var reader = new StreamReader(httpContext.Response.Body);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal($"{Guid.Empty}|{AppRoles.Admin}|Unassigned|", await reader.ReadToEndAsync());
    }



    [Fact]
    public async Task Create_when_the_signed_in_caller_holds_the_permission_lets_the_request_through()
    {
        await using var app = ApiHost.Create(LocalInDevelopment);
        app.MapGet(Probe, () => Results.Ok()).RequirePermission(Permissions.ManageSettings);

        var httpContext = await CallAsync(app);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
    }



    [Fact]
    public async Task Create_when_nobody_is_signed_in_answers_an_endpoint_of_a_permission_with_the_problem_of_401()
    {
        await using var app = ApiHost.Create([]);
        app.MapGet(Probe, () => Results.Ok()).RequirePermission(Permissions.ReadOwn);

        var httpContext = await CallAsync(app);

        Assert.Equal(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
    }



    [Fact]
    public async Task Create_when_the_signed_in_caller_lacks_the_role_answers_with_the_problem_of_403()
    {
        await using var app = ApiHost.Create(LocalInDevelopment);
        app.MapGet(Probe, () => Results.Ok()).RequireAuthorization(policy => policy.RequireRole(AppRoles.Viewer));

        var httpContext = await CallAsync(app);

        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.Forbidden, ProblemExceptionHandler.TraceIdOf(httpContext)),
            await ProblemBody.ReadAsync(httpContext)
        );
    }



    [Fact]
    public void Create_when_the_mode_is_Local_outside_Development_does_not_start()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => ApiHost.Create(["--Auth:Mode=Local", "--environment=Production"]));

        Assert.StartsWith("Auth:Mode is Local", thrown.Message, StringComparison.Ordinal);
    }



    private static string[] LocalInDevelopment => ["--Auth:Mode=Local", "--environment=Development"];



    private static async Task<DefaultHttpContext> CallAsync(WebApplication app)
    {
        var probe = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => string.Equals(endpoint.RoutePattern.RawText, Probe, StringComparison.Ordinal));
        app.Run(context => probe.RequestDelegate!(context));

        using var scope = app.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, TraceIdentifier = "call-1" };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = Probe;
        httpContext.Response.Body = new MemoryStream();
        httpContext.SetEndpoint(probe);
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = httpContext;

        await ((IApplicationBuilder)app).Build()(httpContext);

        return httpContext;
    }
}
