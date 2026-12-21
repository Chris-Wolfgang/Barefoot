using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Hardening;

/// <summary>
/// <see cref="WebHardening"/> and <see cref="SecurityHeaders"/>, run in memory: every answer of the
/// web host carries the security headers, the page's one inline script carries the request's nonce,
/// nothing is compressed, forwarded headers count only behind a proxy, and a wrong session lifetime
/// stops the host.
/// </summary>
public sealed partial class SecurityHeadersTests
{
    private static readonly Uri Secure = new("https://www.example.com/");

    private static readonly Uri Plain = new UriBuilder(Uri.UriSchemeHttp, "www.example.com").Uri;



    [Theory]
    [InlineData("/")]
    [InlineData("/not-found")]
    [InlineData(WebHost.HealthPath)]
    [InlineData("/app.css")]
    public async Task Get_when_anything_is_asked_for_sends_the_security_headers(string path)
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        using var answer = await client.GetAsync(new Uri(path, UriKind.Relative));

        var policy = Assert.Single(answer.Headers.GetValues("Content-Security-Policy"));
        Assert.Matches(PolicyPattern(), policy);
        Assert.Equal("nosniff", Assert.Single(answer.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(answer.Headers.GetValues("Referrer-Policy")));
        Assert.Equal(SecurityHeaders.PermissionsPolicy, Assert.Single(answer.Headers.GetValues("Permissions-Policy")));
    }



    [Fact]
    public async Task Get_when_a_page_is_asked_for_admits_its_import_map_by_the_nonce_of_the_request()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = host.CreateClient();

        using var first = await client.GetAsync(new Uri("/", UriKind.Relative));
        using var second = await client.GetAsync(new Uri("/", UriKind.Relative));

        var nonce = PolicyPattern()
            .Match(Assert.Single(first.Headers.GetValues("Content-Security-Policy")))
            .Groups["nonce"]
            .Value;
        // The page writes a + in the base64 nonce as &#x2B;, which the browser reads back as +.
        var html = WebUtility.HtmlDecode(await first.Content.ReadAsStringAsync());
        Assert.Contains($"nonce=\"{nonce}\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(nonce, Assert.Single(second.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
    }



    [Fact]
    public void NonceOf_when_there_is_no_request_or_no_nonce_is_null()
    {
        Assert.Null(SecurityHeaders.NonceOf(null));
        Assert.Null(SecurityHeaders.NonceOf(new DefaultHttpContext()));
    }



    [Fact]
    public async Task Services_when_the_host_is_built_register_no_response_compression()
    {
        await using var host = new WebApplicationFactory<Program>();

        Assert.Null(host.Services.GetService<IResponseCompressionProvider>());
    }



    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Get_when_a_proxy_says_the_caller_used_https_believes_it_only_behind_a_proxy(bool behindProxy, bool believed)
    {
        await using var host = Production(builder => builder.UseSetting(WebHardening.BehindProxyKey, behindProxy.ToString()));
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Plain });
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(WebHost.HealthPath, UriKind.Relative));
        request.Headers.Add("X-Forwarded-Proto", Uri.UriSchemeHttps);

        using var answer = await client.SendAsync(request);

        // HSTS is sent only on an HTTPS request, so it shows which scheme the host believed.
        Assert.Equal(believed, answer.Headers.Contains("Strict-Transport-Security"));
    }



    [Fact]
    public async Task Services_when_the_host_is_built_trust_the_forwarded_scheme_and_caller_from_any_proxy()
    {
        await using var host = new WebApplicationFactory<Program>();

        var options = host
            .Services
            .GetRequiredService<IOptions<ForwardedHeadersOptions>>()
            .Value;

        // The ingress's address is not known in advance, so no network or proxy is singled out.
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Empty(options.KnownIPNetworks);
        Assert.Empty(options.KnownProxies);
    }



    [Fact]
    public async Task Get_when_the_host_is_behind_no_proxy_by_default_keeps_the_scheme_it_was_reached_by()
    {
        await using var host = Production(_ => { });
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = Secure });

        using var answer = await client.GetAsync(new Uri(WebHost.HealthPath, UriKind.Relative));

        Assert.True(answer.Headers.Contains("Strict-Transport-Security"));
    }



    [Fact]
    public async Task Start_when_a_session_lifetime_is_wrong_refuses_naming_the_key()
    {
        // Started directly: the in-memory test host can find a host that refused already disposed.
        await using var host = WebHost.Create
        (
            [
                "--applicationName=Wolfgang.Barefoot.Web",
                "--environment=Production",
                "--Api:BaseUrl=https://api.example.com/",
                $"--{SessionLifetimeOptions.IdleMinutesKey}=0",
            ]
        );

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(CancellationToken.None));

        Assert.Contains(SessionLifetimeOptions.IdleMinutesKey, exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Start_when_the_session_lifetimes_are_configured_binds_them()
    {
        await using var host = Production
        (
            builder => builder
                .UseSetting(SessionLifetimeOptions.AbsoluteHoursKey, "2")
                .UseSetting(SessionLifetimeOptions.IdleMinutesKey, "15")
        );

        var options = host
            .Services
            .GetRequiredService<IOptions<SessionLifetimeOptions>>()
            .Value;

        Assert.Equal(TimeSpan.FromHours(2), options.Absolute);
        Assert.Equal(TimeSpan.FromMinutes(15), options.Idle);
    }



    private static WebApplicationFactory<Program> Production(Action<IWebHostBuilder> configure)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder =>
                {
                    builder
                        .UseEnvironment("Production")
                        .UseSetting("Api:BaseUrl", "https://api.example.com/");
                    configure(builder);
                }
            );
    }



    [GeneratedRegex("\\Adefault-src 'self'; script-src 'self' 'nonce-(?<nonce>[A-Za-z0-9+/]{22}==)'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'\\z", RegexOptions.None, 1000)] // DevSkim: ignore DS172412 - a CSP keyword, not C# unsafe code
    private static partial Regex PolicyPattern();
}
