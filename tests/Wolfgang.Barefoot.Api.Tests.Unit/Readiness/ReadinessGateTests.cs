using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ReadinessGateTests
{
    [Fact]
    public async Task MapGated_when_the_database_is_not_ready_answers_503_and_does_not_run_the_endpoint()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Behind));
        var ran = false;
        await using var app = AppWith(readiness, () => ran = true);
        var httpContext = ContextOf(app);

        await EndpointOf(app).RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, httpContext.Response.StatusCode);
        Assert.Equal(DatabaseErrors.MissingMigration.Name, (await ProblemBody.ReadAsync(httpContext))!.Code);
        Assert.False(ran);
    }



    [Fact]
    public async Task MapGated_when_never_asked_starts_the_probe_and_answers_waking()
    {
        using var gate = new SemaphoreSlim(0);
        var readiness = Readinesses.New(Held(gate), TestClock.Create());
        await using var app = AppWith(readiness, () => true);
        var httpContext = ContextOf(app);

        await EndpointOf(app).RequestDelegate!(httpContext);
        gate.Release();

        Assert.Equal(1, readiness.Attempts);
        Assert.Equal(DatabaseErrors.Waking.Name, (await ProblemBody.ReadAsync(httpContext))!.Code);
    }



    [Fact]
    public async Task MapGated_when_the_database_is_ready_runs_the_endpoint()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));
        var ran = false;
        await using var app = AppWith(readiness, () => ran = true);
        var httpContext = ContextOf(app);

        await EndpointOf(app).RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.True(ran);
    }



    [Fact]
    public async Task MapGated_when_an_endpoint_is_mapped_keeps_its_route_and_lists_the_503_in_its_metadata()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));
        await using var app = AppWith(readiness, () => true);

        var endpoint = EndpointOf(app);

        Assert.Equal("/data", endpoint.RoutePattern.RawText);
        Assert.Contains(ReadinessProblem.Produces, endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>());
    }



    [Fact]
    public void Ctor_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => new ReadinessGate(null!));
    }



    [Fact]
    public async Task InvokeAsync_when_given_no_next_throws()
    {
        var gate = new ReadinessGate(Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create()));

        await Assert.ThrowsAsync<ArgumentNullException>("next", async () => await gate.InvokeAsync(null!, null!));
    }



    private static WebApplication AppWith(DatabaseReadiness readiness, Func<bool> handler)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(readiness);
        var app = builder.Build();
        ReadinessGate
            .MapGated(app)
            .MapGet("/data", () => handler());

        return app;
    }



    private static RouteEndpoint EndpointOf(WebApplication app)
    {
        return ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single();
    }



    private static DefaultHttpContext ContextOf(WebApplication app)
    {
        return new DefaultHttpContext
        {
            RequestServices = app.Services,
            Response = { Body = new MemoryStream() },
        };
    }



    private static Func<CancellationToken, Task<SchemaStatus>> Held(SemaphoreSlim gate)
    {
        return async token =>
        {
            await gate.WaitAsync(token);

            return Readinesses.Current;
        };
    }
}
