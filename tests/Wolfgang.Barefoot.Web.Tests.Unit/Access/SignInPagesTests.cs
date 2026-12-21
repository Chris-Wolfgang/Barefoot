using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="SignInPages"/> on the host in <see cref="WebSignInMode.Entra"/>, run in memory with no Entra:
/// a person who is not signed in sees the site's own page, only what that page needs is open to them, they land
/// only on an address of this site, and a person whose token was lost never sees the page.
/// </summary>
public sealed class SignInPagesTests
{
    private const string Scope = "api://barefoot-api/access_as_user";

    private static readonly Uri Authorize = new("https://login.example.com/tenant/oauth2/v2.0/authorize");

    private static readonly Uri Root = new("https://www.example.com/");



    [Fact]
    public async Task Page_when_nobody_is_signed_in_shows_the_sign_in_without_the_shell_or_a_script()
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.GetAsync(Relative("/sign-in?returnUrl=%2Fsearches%3Fpage%3D2"));
        var html = WebUtility.HtmlDecode(await answer.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("text/html", answer.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("<title>Sign in | Barefoot Vacation</title>", html, StringComparison.Ordinal);
        Assert.Contains("width=device-width", html, StringComparison.Ordinal);
        Assert.Contains("for Sandals & Beaches resorts", html, StringComparison.Ordinal);
        Assert.Contains(ProductText.NotAffiliated, html, StringComparison.Ordinal);
        Assert.Contains("By invitation only", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/authentication/sign-in?returnUrl=%2Fsearches%3Fpage%3D2\">Sign in with Microsoft</a>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/authentication/sign-in?returnUrl=%2Fsearches%3Fpage%3D2&chooseAccount=true\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<form", html, StringComparison.Ordinal);
        Assert.DoesNotContain("shell-", html, StringComparison.Ordinal);
        Assert.Contains("default-src 'self'", Assert.Single(answer.Headers.GetValues("Content-Security-Policy")), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Page_when_nobody_is_signed_in_loads_every_asset_it_names()
    {
        await using var host = Entra();
        using var client = Browser(host);

        var html = await client.GetStringAsync(Relative(SignInPages.PagePath));
        using var css = await client.GetAsync(Relative("/sign-in.css"));

        Assert.Equal(2, html.Split("<link").Length);
        Assert.Contains("<link rel=\"stylesheet\" href=\"/sign-in.css\"", html, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, css.StatusCode);
        Assert.Equal("text/css", css.Content.Headers.ContentType?.MediaType);
        Assert.Contains(".signin-card", await css.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }



    [Fact]
    public async Task Endpoints_when_entra_signs_in_opens_only_the_page_its_stylesheet_the_start_and_the_probe()
    {
        await using var host = Entra();
        using var client = Browser(host);

        var open = host
            .Services
            .GetRequiredService<EndpointDataSource>()
            .Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(endpoint => endpoint.Metadata.GetMetadata<StaticAssetDescriptor>()?.AssetPath ?? ((RouteEndpoint)endpoint).RoutePattern.RawText!)
            .Select(path => path.StartsWith("sign-in.css.", StringComparison.Ordinal) ? "sign-in.css" : path)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["/authentication/sign-in", "/health", "/sign-in", "sign-in.css"], open);
    }



    [Theory]
    [InlineData("/")]
    [InlineData("/not-found")]
    [InlineData("/app.css")]
    [InlineData("/time-zone.js")]
    [InlineData("/_framework/blazor.web.js")]
    public async Task Get_when_nobody_is_signed_in_keeps_the_rest_of_the_site_behind_the_page(string path)
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.GetAsync(Relative(path));

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(SignInPages.PagePath, answer.Headers.Location?.AbsolutePath);
    }



    [Fact]
    public async Task Post_when_nobody_is_signed_in_shows_the_page_without_an_address_to_come_back_to()
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.PostAsync(Relative(WebSignIn.SignOutPath), content: null);

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(SignInPages.PagePath, answer.Headers.Location?.OriginalString);
    }



    [Fact]
    public async Task Page_when_someone_is_signed_in_already_sends_them_on()
    {
        await using var host = Entra(new RecordingTokenAcquisition("the-token"));
        using var client = Browser(host);

        using var answer = await client.SendAsync(WithSession(host, "/sign-in?returnUrl=%2Fsearches"));

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal("/searches", answer.Headers.Location?.OriginalString);
    }



    [Fact]
    public async Task Start_when_asked_sends_the_person_to_entra_and_brings_them_back_to_their_page()
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.GetAsync(Relative("/authentication/sign-in?returnUrl=%2Fsearches%3Fpage%3D2"));

        AssertGoesToEntra(answer);
        Assert.Equal("/searches?page=2", LandsOn(host, answer));
        Assert.False(QueryOf(answer).ContainsKey("prompt"));
    }



    [Fact]
    public async Task Start_when_the_person_chooses_an_account_has_entra_ask_which()
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.GetAsync(Relative("/authentication/sign-in?chooseAccount=true"));

        AssertGoesToEntra(answer);
        Assert.Equal("select_account", QueryOf(answer)["prompt"]);
        Assert.Equal("/", LandsOn(host, answer));
    }



    [Theory]
    [InlineData("//example.com")]
    [InlineData("/\\example.com")]
    [InlineData("https://example.com/searches")]
    public async Task Start_when_the_address_is_another_site_brings_them_back_to_the_home_page(string address)
    {
        await using var host = Entra();
        using var client = Browser(host);

        using var answer = await client.GetAsync(Relative(QueryHelpers.AddQueryString(SignInPages.StartPath, "returnUrl", address)));
        var page = await client.GetStringAsync(Relative(QueryHelpers.AddQueryString(SignInPages.PagePath, "returnUrl", address)));

        AssertGoesToEntra(answer);
        Assert.Equal("/", LandsOn(host, answer));
        Assert.DoesNotContain("example.com", page, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Get_when_only_the_cached_token_was_lost_goes_straight_to_entra_and_back()
    {
        await using var host = Entra(LostToken());
        using var client = Browser(host);

        using var answer = await client.SendAsync(WithSession(host, "/searches?page=2"));

        AssertGoesToEntra(answer);
        Assert.Equal("/searches?page=2", new Uri(Root, LandsOn(host, answer)).PathAndQuery);
    }



    [Fact]
    public async Task Post_when_only_the_cached_token_was_lost_shows_the_page()
    {
        await using var host = Entra(LostToken());
        using var client = Browser(host);
        var request = WithSession(host, WebSignIn.SignOutPath);
        request.Method = HttpMethod.Post;

        using var answer = await client.SendAsync(request);

        Assert.Equal(SignInPages.PagePath, answer.Headers.Location?.OriginalString);
    }



    [Fact]
    public async Task Get_when_the_mode_signs_nobody_in_has_no_sign_in_page()
    {
        await using var host = new WebApplicationFactory<Program>();
        using var client = Browser(host);

        using var page = await client.GetAsync(Relative(SignInPages.PagePath));
        using var start = await client.GetAsync(Relative(SignInPages.StartPath));

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (page.StatusCode, start.StatusCode));
    }



    private static void AssertGoesToEntra(HttpResponseMessage answer)
    {
        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Equal(Authorize.AbsoluteUri, answer.Headers.Location?.GetLeftPart(UriPartial.Path));
    }



    private static Dictionary<string, Microsoft.Extensions.Primitives.StringValues> QueryOf(HttpResponseMessage answer)
    {
        return QueryHelpers.ParseQuery(answer.Headers.Location!.Query);
    }



    /// <summary>Where the sign-in this answer starts ends: the address Entra carries back, protected, in its state.</summary>
    private static string? LandsOn(WebApplicationFactory<Program> host, HttpResponseMessage answer)
    {
        var state = QueryOf(answer)["state"].ToString();

        return host
            .Services
            .GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme)
            .StateDataFormat
            .Unprotect(state)?
            .RedirectUri;
    }



    private static HttpRequestMessage WithSession(WebApplicationFactory<Program> host, string path)
    {
        var options = host
            .Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var person = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "Ada Lovelace")], "test"));

        // A session says when it began, or it is taken as past its absolute lifetime.
        WebSession.Begin
        (
            person,
            host
                .Services
                .GetRequiredService<TimeProvider>()
                .GetUtcNow()
        );

        // The session names the sign-in that made it, or OpenID Connect does not take it as its own.
        var properties = new AuthenticationProperties(new Dictionary<string, string?>(StringComparer.Ordinal) { [".AuthScheme"] = OpenIdConnectDefaults.AuthenticationScheme });
        var ticket = options.TicketDataFormat.Protect(new AuthenticationTicket(person, properties, CookieAuthenticationDefaults.AuthenticationScheme));

        var request = new HttpRequestMessage(HttpMethod.Get, Relative(path));
        request.Headers.Add("Cookie", $"{options.Cookie.Name}={ticket}");
        return request;
    }



    private static RecordingTokenAcquisition LostToken()
    {
        return new RecordingTokenAcquisition("the-token")
        {
            Refusal = new MicrosoftIdentityWebChallengeUserException(new MsalUiRequiredException("user_null", "No account in the cache."), [Scope]),
        };
    }



    private static Uri Relative(string path)
    {
        return new Uri(path, UriKind.Relative);
    }



    private static HttpClient Browser(WebApplicationFactory<Program> host)
    {
        return host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = Root });
    }



    private static WebApplicationFactory<Program> Entra(ITokenAcquisition? tokens = null)
    {
        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder
                    .UseSetting(WebSignIn.ModeKey, nameof(WebSignInMode.Entra))
                    .UseSetting("AzureAd:TenantId", "tenant")
                    .UseSetting("AzureAd:ClientId", "web-client")
                    .UseSetting(WebSignIn.ScopeKey, Scope)
                    .ConfigureTestServices
                    (
                        services =>
                        {
                            services.PostConfigure<OpenIdConnectOptions>
                            (
                                OpenIdConnectDefaults.AuthenticationScheme,
                                // Entra's address, so the test never asks it for its metadata.
                                options => options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>
                                (
                                    new OpenIdConnectConfiguration { AuthorizationEndpoint = Authorize.AbsoluteUri }
                                )
                            );

                            if (tokens is not null)
                            {
                                services.AddSingleton(tokens);
                            }
                        }
                    )
            );
    }
}
