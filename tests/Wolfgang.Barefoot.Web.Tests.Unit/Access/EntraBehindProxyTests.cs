using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="WebHost"/> in <see cref="WebSignInMode.Entra"/> behind a proxy that ends TLS: the sign-in
/// challenge runs after the forwarded headers and the security headers, so it is built with the
/// caller's scheme and carries the headers (issue #923).
/// </summary>
public sealed class EntraBehindProxyTests
{
    private static readonly Uri Plain = new UriBuilder(Uri.UriSchemeHttp, "www.example.com").Uri;



    [Fact]
    public async Task Get_when_a_proxy_says_https_sends_them_to_sign_in_over_https()
    {
        await using var host = EntraBehindProxy();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = Plain });

        using var answer = await client.SendAsync(ForwardedHttps());

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(Uri.UriSchemeHttps, answer.Headers.Location?.Scheme);
    }



    [Fact]
    public async Task Get_when_the_sign_in_challenge_answers_sends_the_security_headers()
    {
        await using var host = EntraBehindProxy();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = Plain });

        using var answer = await client.SendAsync(ForwardedHttps());

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.True(answer.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", Assert.Single(answer.Headers.GetValues("X-Content-Type-Options")));
        Assert.Equal("no-referrer", Assert.Single(answer.Headers.GetValues("Referrer-Policy")));
    }



    private static HttpRequestMessage ForwardedHttps()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        request.Headers.Add("X-Forwarded-Proto", Uri.UriSchemeHttps);

        return request;
    }



    private static WebApplicationFactory<Program> EntraBehindProxy()
    {
        var authorize = new Uri("https://login.example.com/tenant/oauth2/v2.0/authorize");

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder
                    .UseEnvironment("Production")
                    .UseSetting("Api:BaseUrl", "https://api.example.com/")
                    .UseSetting(WebHardening.BehindProxyKey, bool.TrueString)
                    .UseSetting(WebSignIn.ModeKey, nameof(WebSignInMode.Entra))
                    .UseSetting("AzureAd:TenantId", "tenant")
                    .UseSetting("AzureAd:ClientId", "web-client")
                    .UseSetting(WebSignIn.ScopeKey, "api://barefoot-api/access_as_user")
                    .ConfigureServices
                    (
                        services => services.PostConfigure<OpenIdConnectOptions>
                        (
                            OpenIdConnectDefaults.AuthenticationScheme,
                            // The sign-in page's address, so the test never asks Entra for its metadata.
                            options => options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>
                            (
                                new OpenIdConnectConfiguration { AuthorizationEndpoint = authorize.AbsoluteUri }
                            )
                        )
                    )
            );
    }
}
