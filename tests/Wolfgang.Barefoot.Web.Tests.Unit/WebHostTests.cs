using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit;

/// <summary>
/// <see cref="WebHost"/>, run in memory: each page renders inside the shell on the server, the health
/// probe answers without the API, and a missing API address stops the host.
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
        await using var host = Production("https://api.example.com/");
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



    [Fact]
    public async Task Start_when_the_api_address_is_not_set_refuses_naming_the_key()
    {
        // Started directly: the in-memory test host can find a host that refused already disposed.
        await using var host = WebHost.Create(["--applicationName=Wolfgang.Barefoot.Web", "--environment=Production"]);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(CancellationToken.None));

        Assert.Contains(ApiOptions.BaseUrlKey, exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Services_when_a_circuit_asks_for_the_api_client_gives_one_on_the_configured_address()
    {
        await using var host = Production("https://api.example.com/");
        using var scope = host
            .Services
            .CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ApiClient.ApiClient>());
    }



    private static WebApplicationFactory<Program> Production(string? baseUrl)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder
                    .UseEnvironment("Production")
                    .UseSetting(ApiOptions.BaseUrlKey, baseUrl)
            );
    }
}
