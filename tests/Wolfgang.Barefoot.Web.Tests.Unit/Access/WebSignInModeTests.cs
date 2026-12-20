using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="WebSignIn.ModeOf"/>, <see cref="WebSignIn.RequireKeys"/> and the session cookie: the
/// sign-in mode is checked, by key, before the web host starts.
/// </summary>
public sealed class WebSignInModeTests : IDisposable
{
    private const string Scope = "api://barefoot-api/access_as_user";

    private static readonly ClaimsPrincipal Person = new(new ClaimsIdentity([new Claim("name", "Ada Lovelace")], "test"));

    private readonly CancellationTokenSource _aborted = new();



    [Theory]
    [InlineData(null, "None")]
    [InlineData(" ", "None")]
    [InlineData("None", "None")]
    [InlineData("Local", "Local")]
    [InlineData("Entra", "Entra")]
    public void ModeOf_when_in_development_reads_the_named_mode(string? value, string expected)
    {
        Assert.Equal(Enum.Parse<WebSignInMode>(expected), WebSignIn.ModeOf(Configuration((WebSignIn.ModeKey, value)), Environment(Environments.Development)));
    }



    [Fact]
    public void ModeOf_when_local_outside_development_refuses_naming_the_key()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSignIn.ModeOf(Configuration((WebSignIn.ModeKey, "Local")), Environment(Environments.Production)));

        Assert.Equal("Auth:Mode is Local, which only a Development environment may use; this environment is Production.", exception.Message);
    }



    [Fact]
    public void ModeOf_when_entra_outside_development_reads_it()
    {
        Assert.Equal(WebSignInMode.Entra, WebSignIn.ModeOf(Configuration((WebSignIn.ModeKey, "Entra")), Environment(Environments.Production)));
    }



    [Theory]
    [InlineData("entra")]
    [InlineData("Password")]
    public void ModeOf_when_the_value_names_no_mode_refuses_naming_the_key(string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSignIn.ModeOf(Configuration((WebSignIn.ModeKey, value)), Environment(Environments.Development)));

        Assert.Equal($"Auth:Mode is '{value}', which is not a sign-in mode. Use None, Local or Entra.", exception.Message);
    }



    [Fact]
    public void RequireKeys_when_none_is_set_names_every_key()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => WebSignIn.RequireKeys(Configuration((WebSignIn.ScopeKey, " "))));

        Assert.Equal
        (
            "Auth:Mode is Entra, which needs AzureAd:Instance, AzureAd:TenantId, AzureAd:ClientId, Api:Scope. Set them from the web host's app registration and the API's scope.",
            exception.Message
        );
    }



    [Fact]
    public void RequireKeys_when_every_key_is_set_passes()
    {
        var configuration = Configuration
        (
            ("AzureAd:Instance", "https://login.example.com/"),
            ("AzureAd:TenantId", "tenant"),
            ("AzureAd:ClientId", "client"),
            (WebSignIn.ScopeKey, "api://api/access")
        );

        var exception = Record.Exception(() => WebSignIn.RequireKeys(configuration));

        Assert.Null(exception);
    }



    [Fact]
    public void KeepSessionOnServer_when_applied_keeps_the_cookie_from_script_and_plain_http()
    {
        var options = new CookieAuthenticationOptions();

        WebSignIn.KeepSessionOnServer(options, Scope);

        Assert.True(options.Cookie.HttpOnly);
        Assert.Equal(CookieSecurePolicy.Always, options.Cookie.SecurePolicy);
        Assert.Equal(SameSiteMode.Lax, options.Cookie.SameSite);
    }



    [Fact]
    public async Task KeepSessionOnServer_when_the_cache_holds_the_person_keeps_the_cookie_and_asks_on_the_scope()
    {
        var tokens = new RecordingTokenAcquisition("the-token");
        var context = Validating(tokens, out var options);

        await options.Events.OnValidatePrincipal(context);

        Assert.Same(Person, context.Principal);
        Assert.Equal([Scope], tokens.Scopes);
        Assert.Same(Person, tokens.User);
        Assert.Equal(context.HttpContext.RequestAborted, tokens.CancellationToken);
    }



    [Fact]
    public async Task KeepSessionOnServer_when_no_token_can_be_had_without_a_prompt_drops_the_cookie()
    {
        var refusal = new MicrosoftIdentityWebChallengeUserException(new MsalUiRequiredException("user_null", "No account in the cache."), [Scope], null);
        var context = Validating(new RecordingTokenAcquisition("the-token") { Refusal = refusal }, out var options);

        await options.Events.OnValidatePrincipal(context);

        Assert.Null(context.Principal);
    }



    private CookieValidatePrincipalContext Validating(RecordingTokenAcquisition tokens, out CookieAuthenticationOptions options)
    {
        options = new CookieAuthenticationOptions();
        WebSignIn.KeepSessionOnServer(options, Scope);

        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton<ITokenAcquisition>(tokens)
                .BuildServiceProvider(),
            RequestAborted = _aborted.Token,
        };

        return new CookieValidatePrincipalContext
        (
            http,
            new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler)),
            options,
            new AuthenticationTicket(Person, CookieAuthenticationDefaults.AuthenticationScheme)
        );
    }



    private static IConfiguration Configuration(params (string Key, string? Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
    }



    private static HostingEnvironment Environment(string name)
    {
        return new HostingEnvironment { EnvironmentName = name};
    }



    /// <inheritdoc />
    public void Dispose()
    {
        _aborted.Dispose();
    }
}
