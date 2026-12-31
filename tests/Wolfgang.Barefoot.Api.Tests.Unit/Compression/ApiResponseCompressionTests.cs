using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Wolfgang.Barefoot.Api.Compression;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Compression;

/// <summary>
/// The API's response compression (ADR 0012 §6), read without starting a server: a data response is
/// compressed with Brotli or gzip over HTTPS, an authentication endpoint never is (BREACH).
/// </summary>
public sealed class ApiResponseCompressionTests
{
    [Fact]
    public void AddApiResponseCompression_when_added_compresses_over_https()
    {
        using var services = Services();

        Assert.True(services.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value.EnableForHttps);
    }



    [Fact]
    public void AddApiResponseCompression_when_added_compresses_the_default_media_types_and_problem_details()
    {
        using var services = Services();

        var mimeTypes = services.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value.MimeTypes;

        Assert.Equal("application/problem+json", ApiResponseCompression.ProblemMediaType);
        Assert.Equal
        (
            [.. ResponseCompressionDefaults.MimeTypes, ApiResponseCompression.ProblemMediaType],
            mimeTypes
        );
    }



    [Fact]
    public void AddApiResponseCompression_when_added_replaces_the_provider_with_the_endpoint_aware_one()
    {
        using var services = Services();

        Assert.IsType<ApiResponseCompression.EndpointAwareCompressionProvider>(services.GetRequiredService<IResponseCompressionProvider>());
    }



    [Theory]
    [InlineData("br", typeof(BrotliCompressionProvider))]
    [InlineData("gzip", typeof(GzipCompressionProvider))]
    public void GetCompressionProvider_when_the_caller_accepts_an_encoding_uses_its_provider(string encoding, Type expected)
    {
        using var services = Services();
        var context = HttpsCall(services, encoding);

        var provider = services.GetRequiredService<IResponseCompressionProvider>().GetCompressionProvider(context);

        Assert.IsType(expected, provider);
    }



    [Fact]
    public void CheckRequestAcceptsCompression_when_the_endpoint_is_unmarked_accepts_an_https_call()
    {
        using var services = Services();
        var context = HttpsCall(services, "gzip");
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(), "unmarked"));

        Assert.True(services.GetRequiredService<IResponseCompressionProvider>().CheckRequestAcceptsCompression(context));
    }



    [Fact]
    public void CheckRequestAcceptsCompression_when_there_is_no_endpoint_asks_the_framework()
    {
        using var services = Services();
        var context = HttpsCall(services, "gzip");

        Assert.True(services.GetRequiredService<IResponseCompressionProvider>().CheckRequestAcceptsCompression(context));
    }



    [Fact]
    public void CheckRequestAcceptsCompression_when_the_caller_accepts_no_encoding_refuses()
    {
        using var services = Services();
        var context = HttpsCall(services, encoding: null);

        Assert.False(services.GetRequiredService<IResponseCompressionProvider>().CheckRequestAcceptsCompression(context));
    }



    [Fact]
    public void CheckRequestAcceptsCompression_when_the_endpoint_is_marked_refuses()
    {
        using var services = Services();
        var context = HttpsCall(services, "gzip");
        context.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(ApiResponseCompression.NoResponseCompression.Instance), "marked"));

        Assert.False(services.GetRequiredService<IResponseCompressionProvider>().CheckRequestAcceptsCompression(context));
    }



    [Theory]
    [InlineData("application/problem+json", true)]
    [InlineData("application/json", true)]
    [InlineData("image/png", false)]
    public void ShouldCompressResponse_when_the_response_has_a_media_type_asks_the_framework(string contentType, bool expected)
    {
        using var services = Services();
        var context = HttpsCall(services, "gzip");
        context.Response.ContentType = contentType;

        Assert.Equal(expected, services.GetRequiredService<IResponseCompressionProvider>().ShouldCompressResponse(context));
    }



    [Fact]
    public void WithoutResponseCompression_when_called_marks_the_endpoint()
    {
        var builder = new MarkedBuilder();

        var returned = builder.WithoutResponseCompression();

        Assert.Same(builder, returned);
        Assert.Same(ApiResponseCompression.NoResponseCompression.Instance, Assert.Single(builder.Metadata));
    }



    [Fact]
    public async Task Create_when_called_marks_exactly_the_authentication_endpoints_uncompressed()
    {
        await using var app = ApiHost.Create([]);

        var marked = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<ApiResponseCompression.NoResponseCompression>() is not null)
            .Select(endpoint => $"{string.Join(',', endpoint.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods)} {endpoint.RoutePattern.RawText}")
            .Order(StringComparer.Ordinal);

        Assert.Equal
        (
            [
                "GET /api/v0/users/me",
                "POST /api/v0/users/me/sign-in",
                "POST /api/v0/users/me/terms",
                "POST /api/v0/users/{id:guid}/sign-out-everywhere",
                "PUT /api/v0/users/me/profile",
            ],
            marked
        );
    }



    [Fact]
    public async Task Create_when_a_caller_accepts_gzip_compresses_the_answer_of_the_pipeline()
    {
        await using var app = ApiHost.Create([]);
        await using var scope = app.Services.CreateAsyncScope();
        var context = HttpsCall(scope.ServiceProvider, "gzip");
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = ApiHost.RoutePrefix + "/no-such-route";
        context.Response.Body = new MemoryStream();

        await ((IApplicationBuilder)app).Build()(context);

        Assert.Equal("gzip", context.Response.Headers.ContentEncoding.ToString());
    }



    private static ServiceProvider Services()
    {
        return new ServiceCollection()
            .AddLogging()
            .AddApiResponseCompression()
            .BuildServiceProvider();
    }



    private static DefaultHttpContext HttpsCall(IServiceProvider services, string? encoding)
    {
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Scheme = "https";
        if (encoding is not null)
        {
            context.Request.Headers[HeaderNames.AcceptEncoding] = encoding;
        }

        return context;
    }



    /// <summary>An endpoint builder that keeps the metadata its conventions add.</summary>
    private sealed class MarkedBuilder : IEndpointConventionBuilder
    {
        public List<object> Metadata { get; } = [];



        public void Add(Action<EndpointBuilder> convention)
        {
            var endpoint = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/marked"), 0);
            convention(endpoint);
            Metadata.AddRange(endpoint.Metadata);
        }
    }
}
