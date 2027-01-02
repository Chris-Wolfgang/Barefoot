using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Api.Tests.Unit.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class ReadinessEndpointTests
{
    [Fact]
    public async Task MapReadiness_when_the_api_is_built_maps_an_anonymous_route_under_the_prefix()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app, ApiHost.RoutePrefix + "/readiness");

        // The copy for the clients built before the route moved to the root (Barefoot#913): anonymous,
        // and not in the document, whose operation is the root route.
        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.NotNull(endpoint.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>());
        Assert.Null(endpoint.Metadata.GetMetadata<IEndpointNameMetadata>());
        Assert.Equal(["Readiness"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
    }



    [Fact]
    public async Task MapReadiness_when_the_api_is_built_maps_the_operation_at_the_root_for_anyone()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = RouteOf(app, "/readiness");

        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Null(endpoint.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>());
        Assert.Equal(ReadinessEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Readiness"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
    }



    [Fact]
    public async Task Get_when_called_starts_the_probe_and_answers_with_the_state()
    {
        using var gate = new SemaphoreSlim(0);
        var readiness = Readinesses.New(Held(gate), TestClock.Create());
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton(readiness);
        await using var app = builder.Build();
        app.MapReadiness();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app).DataSources.Single().Endpoints.OfType<RouteEndpoint>().Single();
        await endpoint.RequestDelegate!(httpContext);
        gate.Release();

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(1, readiness.Attempts);
        httpContext.Response.Body.Position = 0;
        Assert.Contains("\"code\":\"database.waking\"", await new StreamReader(httpContext.Response.Body).ReadToEndAsync(), StringComparison.Ordinal);
    }



    private static RouteEndpoint RouteOf(WebApplication app, string route)
    {
        return ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal));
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
