using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

/// <summary>A browser on an allowed origin may call the API; any other origin is not told it may (Barefoot#140).</summary>
public sealed class CrossOriginTests
{
    private const string Route = "/api/v0/version";

    private const string Allowed = "https://web.example";



    [Fact]
    public async Task Options_when_an_allowed_origin_asks_before_a_GET_allows_it_without_a_token()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Preflight(Allowed));

        Assert.Equal(System.Net.HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([Allowed], response.Headers.GetValues("Access-Control-Allow-Origin"));
    }



    [Fact]
    public async Task Get_when_an_allowed_origin_calls_names_it_in_the_answer()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, Route);
        request.Headers.Add("Origin", Allowed);

        using var response = await client.SendAsync(request);

        Assert.Equal([Allowed], response.Headers.GetValues("Access-Control-Allow-Origin"));
    }



    [Fact]
    public async Task Options_when_another_origin_asks_does_not_allow_it()
    {
        await using var factory = Factory();
        using var client = factory.CreateClient();

        using var response = await client.SendAsync(Preflight("https://elsewhere.example"));

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }



    private static WebApplicationFactory<Program> Factory()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("Cors:AllowedOrigins:0", Allowed));
    }



    private static HttpRequestMessage Preflight(string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, Route);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        return request;
    }
}
