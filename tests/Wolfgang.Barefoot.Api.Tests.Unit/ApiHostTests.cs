using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The host as <see cref="ApiHost.Create"/> builds it, read without starting it: no server listens.
/// A call is made by handing a <see cref="DefaultHttpContext"/> straight to a request delegate.
/// </summary>
public sealed class ApiHostTests
{
    [Fact]
    public async Task Create_when_called_maps_the_version_route_under_the_prefix()
    {
        await using var app = ApiHost.Create([]);

        var endpoint = VersionRouteOf(app);

        // The copy for the clients built before the route moved to the root (Barefoot#913): anonymous,
        // and not in the document, whose operation is the root route.
        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.NotNull(endpoint.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>());
        Assert.Null(endpoint.Metadata.GetMetadata<IEndpointNameMetadata>());
        Assert.Contains("Version", endpoint.Metadata.GetMetadata<ITagsMetadata>()?.Tags ?? []);
    }



    [Fact]
    public async Task Create_when_called_maps_the_version_operation_at_the_root_for_anyone()
    {
        await using var app = ApiHost.Create([]);

        var endpoint = RouteOf(app, "/version");

        Assert.NotNull(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        Assert.Null(endpoint.Metadata.GetMetadata<IExcludeFromDescriptionMetadata>());
        Assert.Equal(VersionEndpoint.OperationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName);
        Assert.Contains("Version", endpoint.Metadata.GetMetadata<ITagsMetadata>()?.Tags ?? []);
    }



    [Fact]
    public async Task Create_when_called_maps_the_openapi_document_for_anyone()
    {
        await using var app = ApiHost.Create([]);

        var document = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, "/openapi/{documentName}.json", StringComparison.Ordinal));

        Assert.NotNull(document.Metadata.GetMetadata<IAllowAnonymous>());
    }



    [Fact]
    public async Task Create_when_called_writes_json_with_the_contract_context_and_strict_numbers()
    {
        await using var app = ApiHost.Create([]);

        var options = app.Services.GetRequiredService<IOptions<JsonOptions>>().Value.SerializerOptions;

        Assert.Contains(ContractsJson.Default, options.TypeInfoResolverChain);
        Assert.Equal(JsonNumberHandling.Strict, options.NumberHandling);
    }



    [Fact]
    public async Task Create_when_the_document_is_generated_describes_the_contract()
    {
        await using var app = ApiHost.Create([]);

        var document = await app
            .Services
            .GetRequiredKeyedService<IOpenApiDocumentProvider>(ContractVersion.Name)
            .GetOpenApiDocumentAsync(CancellationToken.None);

        Assert.Equal(ContractVersion.Name, document.Info.Version);
        Assert.True(document.Extensions?.ContainsKey(ContractDocument.RevisionMember));
    }



    [Fact]
    public async Task Create_when_the_version_route_is_called_writes_the_current_version()
    {
        await using var app = ApiHost.Create([]);
        await using var scope = app.Services.CreateAsyncScope();
        var httpContext = CallTo(scope.ServiceProvider);

        await VersionRouteOf(app).RequestDelegate!(httpContext);
        httpContext.Response.Body.Position = 0;
        var version = await JsonSerializer.DeserializeAsync(httpContext.Response.Body, ContractsJson.Default.VersionResponse);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(VersionEndpoint.Current, version);
    }



    [Fact]
    public async Task Create_when_nothing_in_the_pipeline_answers_writes_the_problem_of_404()
    {
        await using var app = ApiHost.Create([]);
        await using var scope = app.Services.CreateAsyncScope();
        var httpContext = CallTo(scope.ServiceProvider);

        await ((IApplicationBuilder)app).Build()(httpContext);
        var problem = await ProblemBody.ReadAsync(httpContext);

        Assert.Equal(StatusCodes.Status404NotFound, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NoSuchRoute, ProblemExceptionHandler.TraceIdOf(httpContext)),
            problem
        );
    }



    [Fact]
    public async Task Create_when_the_pipeline_throws_writes_the_problem_of_the_exception()
    {
        await using var app = ApiHost.Create([]);
        app.Run(_ => throw new InvalidOperationException("the connection string is Server=db1"));
        await using var scope = app.Services.CreateAsyncScope();
        var httpContext = CallTo(scope.ServiceProvider);

        await ((IApplicationBuilder)app).Build()(httpContext);
        var problem = await ProblemBody.ReadAsync(httpContext);

        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Unhandled(ProblemExceptionHandler.TraceIdOf(httpContext)),
            problem
        );
    }



    /// <summary>The endpoint the version route under the prefix maps to.</summary>
    private static RouteEndpoint VersionRouteOf(WebApplication app)
    {
        return RouteOf(app, ApiHost.RoutePrefix + "/version");
    }



    /// <summary>The one endpoint whose route is <paramref name="route"/>.</summary>
    private static RouteEndpoint RouteOf(WebApplication app, string route)
    {
        return ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal));
    }



    /// <summary>
    /// A <c>GET</c> to an address no route answers at, with its response body held in memory. It has a
    /// scope of its own, as a request served by the host has: the sign-in resolves scoped services. The
    /// caller owns that scope and disposes it.
    /// </summary>
    private static DefaultHttpContext CallTo(IServiceProvider requestServices)
    {
        var httpContext = new DefaultHttpContext { RequestServices = requestServices, TraceIdentifier = "call-1" };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = ApiHost.RoutePrefix + "/no-such-route";
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }
}
