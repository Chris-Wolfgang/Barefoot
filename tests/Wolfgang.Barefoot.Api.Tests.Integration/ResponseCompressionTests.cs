using System.IO.Compression;
using System.Net;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Compression;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>
/// A data response is compressed with Brotli or gzip when the caller asks for it; an authentication
/// endpoint never answers compressed (ADR 0012 §6, BREACH).
/// </summary>
public sealed class ResponseCompressionTests : IClassFixture<AnotherOwnersData>
{
    private readonly AnotherOwnersData _data;



    public ResponseCompressionTests(AnotherOwnersData data)
    {
        _data = data;
        _data.AsOwner();
    }



    public static TheoryData<string, string> AuthenticationCalls => new()
    {
        { "GET", "/api/v0/users/me" },
        { "POST", "/api/v0/users/me/sign-in" },
    };



    [Theory]
    [InlineData("br")]
    [InlineData("gzip")]
    public async Task Get_when_the_caller_accepts_an_encoding_compresses_a_data_answer_with_it(string encoding)
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/v0/searches", encoding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([encoding], response.Content.Headers.ContentEncoding);
        Assert.Contains("\"items\":", await DecompressedAsync(response, encoding), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_a_data_answer_is_a_problem_compresses_it_too()
    {
        using var response = await SendAsync(HttpMethod.Get, $"/api/v0/searches/{Guid.NewGuid()}", "gzip");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ApiResponseCompression.ProblemMediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(["gzip"], response.Content.Headers.ContentEncoding);
    }



    [Fact]
    public async Task Get_when_the_caller_accepts_no_encoding_answers_uncompressed()
    {
        using var response = await SendAsync(HttpMethod.Get, "/api/v0/searches", encoding: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.DoesNotContain("Accept-Encoding", response.Headers.Vary);
    }



    [Theory]
    [MemberData(nameof(AuthenticationCalls))]
    public async Task Call_when_the_endpoint_is_an_authentication_endpoint_answers_uncompressed(string method, string route)
    {
        using var response = await SendAsync(new HttpMethod(method), route, "br, gzip");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(response.Content.Headers.ContentEncoding);
        Assert.Contains("\"displayName\":", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Put_when_an_authentication_endpoint_answers_a_problem_answers_it_uncompressed()
    {
        using var response = await SendAsync(HttpMethod.Put, "/api/v0/users/me/profile", "br, gzip", "{}");

        Assert.Equal(ApiResponseCompression.ProblemMediaType, response.Content.Headers.ContentType?.MediaType);
        Assert.Empty(response.Content.Headers.ContentEncoding);
    }



    [Fact]
    public void Map_when_the_API_starts_marks_exactly_the_authentication_endpoints_uncompressed()
    {
        var marked = _data
            .Factory
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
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



    // Over HTTPS, as the API is reached: compression there is what BREACH is about.
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string route, string? encoding, string? json = null)
    {
        using var http = _data.Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var request = new HttpRequestMessage(method, route);
        if (encoding is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Encoding", encoding);
        }

        if (json is not null)
        {
            request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        }

        return await http.SendAsync(request);
    }



    private static async Task<string> DecompressedAsync(HttpResponseMessage response, string encoding)
    {
        await using var body = await response.Content.ReadAsStreamAsync();
        await using Stream decompressed = string.Equals(encoding, "br", StringComparison.Ordinal)
            ? new BrotliStream(body, CompressionMode.Decompress)
            : new GZipStream(body, CompressionMode.Decompress);
        using var reader = new StreamReader(decompressed);

        return await reader.ReadToEndAsync();
    }
}
