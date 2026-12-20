using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="WebHost"/> in <see cref="WebSignInMode.Entra"/>, run in memory with no Entra: a person who
/// is not signed in is sent to sign in, the health probe still answers, and a missing key stops the host.
/// </summary>
public sealed class WebSignInHostTests
{
    private static readonly Uri Authorize = new("https://login.example.com/tenant/oauth2/v2.0/authorize");



    [Fact]
    public async Task Get_when_nobody_is_signed_in_sends_them_to_sign_in()
    {
        await using var host = Entra();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://www.example.com/") });

        using var answer = await client.GetAsync(new Uri("/searches", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.StartsWith(Authorize.AbsoluteUri, answer.Headers.Location?.AbsoluteUri, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_the_health_probe_asks_answers_without_a_sign_in()
    {
        await using var host = Entra();
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var answer = await client.GetAsync(new Uri(WebHost.HealthPath, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
    }



    [Fact]
    public async Task Services_when_entra_signs_in_gives_the_api_client_the_signed_in_person_token()
    {
        await using var host = Entra();
        using var scope = host
            .Services
            .CreateScope();

        Assert.IsType<SignedInUserToken>(scope.ServiceProvider.GetRequiredService<ITokenProvider>());
    }



    [Fact]
    public async Task Services_when_no_sign_in_is_named_sends_no_token()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var scope = host
            .Services
            .CreateScope();

        Assert.Same(NoSignIn.Instance, scope.ServiceProvider.GetRequiredService<ITokenProvider>());
    }



    [Fact]
    public async Task Start_when_entra_lacks_a_key_refuses_naming_it()
    {
        await using var host = new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder.UseSetting(WebSignIn.ModeKey, nameof(WebSignInMode.Entra))
            );

        var exception = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("AzureAd:TenantId, AzureAd:ClientId, Api:Scope", exception.ToString(), StringComparison.Ordinal);
    }



    private static WebApplicationFactory<Program> Entra()
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder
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
                                new OpenIdConnectConfiguration { AuthorizationEndpoint = Authorize.AbsoluteUri }
                            )
                        )
                    )
            );
    }
}
