using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Validators;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// The web host in <see cref="WebSignInMode.Entra"/> run in memory, with one browser, and the whole OIDC
/// code flow of <c>Microsoft.Identity.Web</c> against answers of Entra and of the API made here. The real
/// handlers redeem the code, cache the token and write the cookie, so a test sees them in their real order.
/// </summary>
internal sealed class EntraSession : IAsyncDisposable
{
    internal const string Scope = "api://barefoot-api/access_as_user";

    internal const string ApiToken = "the-api-token";

    private const string Tenant = "11111111-1111-1111-1111-111111111111";

    private const string ObjectId = "22222222-2222-2222-2222-222222222222";

    private const string Issuer = "https://login.microsoftonline.com/" + Tenant + "/v2.0";

    /// <summary>A tenant other than the web host's.</summary>
    internal const string AnotherTenant = "33333333-3333-3333-3333-333333333333";

    // The browser's cookies expire by the machine's clock, so the host's clock runs ahead of it.
    private static readonly DateTimeOffset Start = new(2099, 1, 14, 12, 0, 0, TimeSpan.Zero);

    private readonly RSA _key = RSA.Create(2048);

    private readonly WebApplicationFactory<Program> _host;

    private readonly HttpClient _browser;

    private readonly RecordingHttpHandler _entra;

    private readonly string _tokenTenant;

    private string _nonce = string.Empty;



    /// <summary>Starts the host.</summary>
    /// <param name="api">Answers the web host's calls to the API.</param>
    /// <param name="tokenTenant">The tenant that issues the ID token Entra answers with (the web host's when not given).</param>
    internal EntraSession(Func<HttpRequestMessage, HttpResponseMessage> api, string tokenTenant = Tenant)
    {
        _tokenTenant = tokenTenant;
        Api = new RecordingHttpHandler(api);
        _entra = new RecordingHttpHandler(AnswerOfEntra);
        _host = new WebApplicationFactory<Program>()
            .WithWebHostBuilder
            (
                builder => builder
                    .UseSetting(WebSignIn.ModeKey, nameof(WebSignInMode.Entra))
                    .UseSetting("AzureAd:TenantId", Tenant)
                    .UseSetting("AzureAd:ClientId", "web-client")
                    .UseSetting("AzureAd:ClientCredentials:0:ClientSecret", "not-a-secret")
                    .UseSetting(WebSignIn.ScopeKey, Scope)
                    .ConfigureServices(Replace)
            );
        _browser = _host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://www.example.com/") });
    }



    /// <summary>The network between the web host and the API.</summary>
    internal RecordingHttpHandler Api { get; }

    /// <summary>The person of the last sign-in, as a page's circuit sees them.</summary>
    internal ClaimsPrincipal? Person { get; private set; }

    /// <summary>The services of the host.</summary>
    internal IServiceProvider Services => _host.Services;

    /// <summary>The clock of the host.</summary>
    internal FakeTimeProvider Clock { get; } = TestClock.At(Start);



    /// <summary>Asks for a page as the browser does, with its cookies and without following a redirect.</summary>
    /// <param name="path">The address of the page.</param>
    internal Task<HttpResponseMessage> GetAsync(string path)
    {
        return _browser.GetAsync(new Uri(path, UriKind.Relative));
    }



    /// <summary>
    /// Asks for a page, starts the sign-in from the site's own sign-in page, and comes back from Entra with a
    /// code, as a browser does.
    /// </summary>
    /// <param name="path">The address of the page.</param>
    /// <returns>Where the browser is sent once the person is signed in.</returns>
    internal async Task<Uri?> SignInAsync(string path)
    {
        using var answer = await ReturnFromEntraAsync(path);

        Assert.Equal(HttpStatusCode.Redirect, answer.StatusCode);

        return answer.Headers.Location;
    }



    /// <summary>
    /// Asks for a page, starts the sign-in from the site's own sign-in page, and comes back from Entra with a
    /// code, as a browser does, whether or not the web host accepts what Entra answers.
    /// </summary>
    /// <param name="path">The address of the page.</param>
    /// <returns>The web host's answer to the browser's return from Entra.</returns>
    internal async Task<HttpResponseMessage> ReturnFromEntraAsync(string path)
    {
        using var page = await GetAsync(path);
        Assert.Equal(SignInPages.PagePath, page.Headers.Location?.AbsolutePath);

        using var challenge = await GetAsync(SignInPages.StartPath + page.Headers.Location!.Query);
        var asked = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        _nonce = asked["nonce"].ToString();

        using var form = new FormUrlEncodedContent
        (
            [
                new KeyValuePair<string, string>("code", "the-code"),
                new KeyValuePair<string, string>("state", asked["state"].ToString()),
            ]
        );

        return await _browser.PostAsync(new Uri("/signin-oidc", UriKind.Relative), form);
    }



    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _browser.Dispose();
        await _host.DisposeAsync();
        _key.Dispose();
    }



    private void Replace(IServiceCollection services)
    {
        services.AddSingleton<TimeProvider>(Clock);

        services.Configure<CookieAuthenticationOptions>
        (
            CookieAuthenticationDefaults.AuthenticationScheme,
            options => options.Events.OnSignedIn = context =>
            {
                Person = context.Principal;

                return Task.CompletedTask;
            }
        );

        // MSAL sends with the unnamed client.
        services
            .AddHttpClient(string.Empty)
            .ConfigurePrimaryHttpMessageHandler(() => _entra);
        services
            .AddHttpClient(WebApi.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => Api);

        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer, AuthorizationEndpoint = "https://login.example.com/authorize" };
        configuration.SigningKeys.Add(new RsaSecurityKey(_key));
        var configurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);

        services.PostConfigure<OpenIdConnectOptions>
        (
            OpenIdConnectDefaults.AuthenticationScheme,
            options =>
            {
                options.ConfigurationManager = configurationManager;

                // The library's own check of the tenant, an AadIssuerValidator kept once per authority for
                // the whole process, asks Entra for its metadata; this one, for the same authority, reads it
                // from the configuration made here.
                options.TokenValidationParameters.IssuerValidator = AadIssuerValidator
                    .GetAadIssuerValidator
                    (
                        options.Authority,
                        httpClient: null,
                        _ => configurationManager
                    )
                    .Validate;
            }
        );
    }



    private HttpResponseMessage AnswerOfEntra(HttpRequestMessage request)
    {
        return request.RequestUri!.AbsolutePath.EndsWith("/token", StringComparison.Ordinal)
            ? RecordingHttpHandler.Json
            (
                HttpStatusCode.OK,
                JsonSerializer.Serialize
                (
                    new Dictionary<string, object>(StringComparer.Ordinal)
                    {
                        ["token_type"] = "Bearer",
                        ["scope"] = Scope,
                        ["expires_in"] = 3600,
                        ["access_token"] = ApiToken,
                        ["refresh_token"] = "the-refresh-token",
                        ["id_token"] = IdToken(),
                        ["client_info"] = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes($$"""{"uid":"{{ObjectId}}","utid":"{{Tenant}}"}""")),
                    }
                )
            )
            : RecordingHttpHandler.Json(HttpStatusCode.OK, "{}");
    }



    private string IdToken()
    {
        return new JsonWebTokenHandler().CreateToken
        (
            new SecurityTokenDescriptor
            {
                Issuer = "https://login.microsoftonline.com/" + _tokenTenant + "/v2.0",
                Audience = "web-client",
                NotBefore = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IssuedAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                Expires = new DateTime(2200, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                SigningCredentials = new SigningCredentials(new RsaSecurityKey(_key), SecurityAlgorithms.RsaSha256),
                Claims = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["oid"] = ObjectId,
                    ["tid"] = _tokenTenant,
                    ["sub"] = "subject",
                    ["name"] = "Ada Lovelace",
                    ["preferred_username"] = "ada@example.com",
                    ["nonce"] = _nonce,
                },
            }
        );
    }
}
