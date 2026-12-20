using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// What <see cref="WebSignIn"/> wires into the web host: who is signed in reaches every component, the
/// session cookie of <see cref="WebSignInMode.Entra"/> is kept on the server, and Sign out is a form post
/// that needs an anti-forgery token.
/// </summary>
public sealed class WebSignInWiringTests
{
    [Fact]
    public void AddWebSignIn_when_called_hands_every_component_who_is_signed_in()
    {
        var builder = WebApplication.CreateBuilder();
        var expected = new ServiceCollection()
            .AddCascadingAuthenticationState()
            .Select(service => service.ServiceType);

        builder.AddWebSignIn();

        Assert.All(expected, type => Assert.Contains(builder.Services, service => service.ServiceType == type));
    }



    [Fact]
    public async Task AddWebSignIn_when_entra_keeps_the_session_cookie_from_script_and_plain_http()
    {
        await using var host = Entra();

        var cookie = host
            .Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme)
            .Cookie;

        Assert.Equal((true, CookieSecurePolicy.Always), (cookie.HttpOnly, cookie.SecurePolicy));
    }



    [Fact]
    public async Task UseWebSignIn_when_entra_maps_sign_out_as_a_post_that_needs_an_antiforgery_token()
    {
        await using var host = Entra();

        var signOut = Assert.Single(Endpoints(host), endpoint => string.Equals(endpoint.RoutePattern.RawText, WebSignIn.SignOutPath, StringComparison.Ordinal));

        Assert.Equal(["POST"], signOut.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods);
        Assert.True(signOut.Metadata.GetRequiredMetadata<IAntiforgeryMetadata>().RequiresValidation);
    }



    [Fact]
    public async Task UseWebSignIn_when_nobody_signs_in_maps_no_sign_out()
    {
        await using var host = new WebApplicationFactory<Program>();

        Assert.DoesNotContain(Endpoints(host), endpoint => string.Equals(endpoint.RoutePattern.RawText, WebSignIn.SignOutPath, StringComparison.Ordinal));
    }



    [Fact]
    public void SignOut_when_called_signs_out_of_the_cookie_and_entra_back_to_the_home_page()
    {
        var result = WebSignIn.SignOut();

        Assert.Equal([CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme], result.AuthenticationSchemes);
        Assert.Equal("/", result.Properties?.RedirectUri);
    }



    [Fact]
    public async Task Arguments_when_null_are_refused()
    {
        var environment = new HostingEnvironment { EnvironmentName = Environments.Development };
        var configuration = new ConfigurationBuilder().Build();

        Assert.Throws<ArgumentNullException>(() => WebSignIn.AddWebSignIn(null!));
        Assert.Throws<ArgumentNullException>(() => WebSignIn.UseWebSignIn(null!));
        Assert.Throws<ArgumentNullException>(() => WebSignIn.ModeOf(null!, environment));
        Assert.Throws<ArgumentNullException>(() => WebSignIn.ModeOf(configuration, null!));
        Assert.Throws<ArgumentNullException>(() => WebSignIn.RequireKeys(null!));
        Assert.Throws<ArgumentNullException>(() => WebSignIn.KeepSessionOnServer(null!, "scope"));
        await Assert.ThrowsAsync<ArgumentNullException>(() => WebSignIn.DropWithoutCachedTokenAsync(null!, "scope"));
    }



    private static IEnumerable<RouteEndpoint> Endpoints(WebApplicationFactory<Program> host)
    {
        using var client = host.CreateClient();

        return host
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .ToList();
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
            );
    }
}
