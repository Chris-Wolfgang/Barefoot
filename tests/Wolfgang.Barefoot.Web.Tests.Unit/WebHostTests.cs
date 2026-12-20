using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Wolfgang.Barefoot.Web.Tests.Unit;

/// <summary>
/// <see cref="WebHost"/>, run in memory: each page renders inside the shell on the server, and the
/// health probe answers without the API.
/// </summary>
public sealed class WebHostTests
{
    private static readonly Uri Secure = new("https://www.example.com/");



    [Theory]
    [InlineData("/", "Barefoot Vacation")]
    [InlineData("/searches", "Searches | Barefoot Vacation")]
    [InlineData("/not-found", "Not found | Barefoot Vacation")]
    public async Task Get_when_a_page_is_asked_for_renders_it_in_the_shell(string path, string title)
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        var html = await client.GetStringAsync(new Uri(path, UriKind.Relative));

        Assert.Contains($"<title>{title}</title>", html, StringComparison.Ordinal);
        Assert.Contains("for Sandals &amp; Beaches resorts", html, StringComparison.Ordinal);
        Assert.Contains("_framework/blazor.web", html, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_the_stylesheet_is_asked_for_serves_it()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        var css = await client.GetStringAsync(new Uri("/app.css", UriKind.Relative));

        Assert.Contains(".shell-name", css, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_the_health_probe_asks_answers_healthy()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        using var answer = await client.GetAsync(new Uri(WebHost.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("Healthy", await answer.Content.ReadAsStringAsync());
    }



    [Fact]
    public async Task Get_when_the_host_runs_outside_development_tells_the_browser_to_keep_to_https()
    {
        await using var host = Production();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Secure });

        using var answer = await client.GetAsync(new Uri(WebHost.HealthPath, UriKind.Relative));

        Assert.True(answer.Headers.Contains("Strict-Transport-Security"));
    }



    [Fact]
    public async Task Get_when_the_host_runs_in_development_leaves_https_to_the_developer()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Secure });

        using var answer = await client.GetAsync(new Uri(WebHost.HealthPath, UriKind.Relative));

        Assert.False(answer.Headers.Contains("Strict-Transport-Security"));
    }



    [Fact]
    public async Task Post_when_a_form_carries_no_antiforgery_token_is_refused()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();
        using var form = new FormUrlEncodedContent([]);

        using var answer = await client.PostAsync(new Uri("/", UriKind.Relative), form);

        Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
    }



    private static WebApplicationFactory<Program> Production()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
    }
}
