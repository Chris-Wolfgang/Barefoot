using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Adds the web host's sign-in by the <see cref="WebSignInMode"/> <see cref="ModeKey"/> names (ADR 0005):
/// in <see cref="WebSignInMode.Entra"/>, OIDC with <c>Microsoft.Identity.Web</c>, a server-side session
/// cookie, the API token acquired on the server into an in-memory cache, and a page for nobody who is
/// not signed in.
/// </summary>
internal static class WebSignIn
{
    /// <summary>The configuration key that names the <see cref="WebSignInMode"/>.</summary>
    public const string ModeKey = "Auth:Mode";

    /// <summary>The configuration section of the web host's app registration.</summary>
    public const string EntraSectionName = "AzureAd";

    /// <summary>
    /// The configuration key of the API's delegated scope the web host asks a token for, such as
    /// <c>api://barefoot-api/access_as_user</c>.
    /// </summary>
    public const string ScopeKey = "Api:Scope";

    /// <summary>The path a signed-in person posts to, from the header, to sign out.</summary>
    public const string SignOutPath = "/authentication/sign-out";



    /// <summary>
    /// The keys <see cref="WebSignInMode.Entra"/> needs: the sign-in authority, the tenant, the web host's
    /// app registration and the API's scope. The credential is not among them: it defaults to the
    /// managed identity (appsettings.json).
    /// </summary>
    internal static readonly IReadOnlyList<string> RequiredKeys =
    [
        EntraSectionName + ":Instance",
        EntraSectionName + ":TenantId",
        EntraSectionName + ":ClientId",
        ScopeKey,
    ];



    /// <summary>
    /// Adds the sign-in by the mode the configuration names. Call it before
    /// <see cref="ApiAccess.WebApi.AddBarefootApi"/>, so the API client sends the signed-in person's token.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="ModeKey"/> names no mode, names <see cref="WebSignInMode.Local"/> outside a Development
    /// environment, or names <see cref="WebSignInMode.Entra"/> without a key of <see cref="RequiredKeys"/>.
    /// The web host does not start.
    /// </exception>
    public static void AddWebSignIn(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder
            .Services
            .AddCascadingAuthenticationState();

        // In None and Local nobody is signed in and every page is open: no scheme, no policy.
        if (ModeOf(builder.Configuration, builder.Environment) != WebSignInMode.Entra)
        {
            return;
        }

        RequireKeys(builder.Configuration);
        AddEntra(builder.Services, builder.Configuration);
    }



    /// <summary>
    /// Maps <see cref="SignOutPath"/>, <see cref="SessionActivity.ReportPath"/> and the sign-in page (<see cref="SignInPages"/>) in
    /// <see cref="WebSignInMode.Entra"/>, and adds the authentication and authorization middleware there.
    /// Called after <c>UseWebHardening</c>: left to itself the host would add that middleware first in the
    /// pipeline, before the forwarded headers and the security headers, so a sign-in challenge behind the
    /// proxy would be built with <c>http</c> and its answer would carry no security headers.
    /// </summary>
    public static void UseWebSignIn(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        if (ModeOf(app.Configuration, app.Environment) == WebSignInMode.Entra)
        {
            // Named here, so the host does not add them ahead of the forwarded and security headers.
            app.UseAuthentication();
            app.UseAuthorization();

            // A form post from the header: the anti-forgery token stops another site signing a person out.
            app
                .MapPost(SignOutPath, SignOut)
                .WithMetadata(new RequireAntiforgeryTokenAttribute());

            app.MapSignInPages();

            // What an open page tells of its person. The cookie handler does the work (SessionActivity); the
            // fallback policy refuses a session that is over. The cookie is SameSite=Lax, so no other site can post here.
            app.MapMethods(SessionActivity.ReportPath, [HttpMethods.Post, HttpMethods.Head], () => TypedResults.NoContent());
        }
    }



    /// <summary>
    /// The mode <see cref="ModeKey"/> names; <see cref="WebSignInMode.None"/> when it is not set.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value names no mode, or names <see cref="WebSignInMode.Local"/> outside Development.</exception>
    internal static WebSignInMode ModeOf(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var value = configuration[ModeKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return WebSignInMode.None;
        }

        if (!Enum.GetNames<WebSignInMode>().Contains(value, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"{ModeKey} is '{value}', which is not a sign-in mode. Use None, Local or Entra.");
        }

        var mode = Enum.Parse<WebSignInMode>(value);
        if (mode == WebSignInMode.Local && !environment.IsDevelopment())
        {
            throw new InvalidOperationException($"{ModeKey} is Local, which only a Development environment may use; this environment is {environment.EnvironmentName}.");
        }

        return mode;
    }



    /// <summary>
    /// Refuses a configuration that lacks a key of <see cref="RequiredKeys"/>, naming every one it lacks.
    /// </summary>
    /// <exception cref="InvalidOperationException">A key is not set.</exception>
    internal static void RequireKeys(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var missing = RequiredKeys
            .Where(key => string.IsNullOrWhiteSpace(configuration[key]))
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"{ModeKey} is Entra, which needs {string.Join(", ", missing)}. Set them from the web host's app registration and the API's scope.");
        }
    }



    /// <summary>
    /// Keeps the session cookie from script and plain http, and drops it when no token can be had for its
    /// person without a prompt (<see cref="DropWithoutCachedTokenAsync"/>).
    /// </summary>
    /// <param name="options">The options of the cookie scheme.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal static void KeepSessionOnServer(CookieAuthenticationOptions options, string scope)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnValidatePrincipal = context => DropWithoutCachedTokenAsync(context, scope);
    }



    /// <summary>
    /// Drops a session cookie whose person has no API token to be had without a prompt. The token cache is
    /// in memory, so after a restart (scale to zero) it no longer holds the person: the cookie is dropped and
    /// the person is sent back to Entra, which signs them in again without a prompt while their Entra session
    /// lasts. A page never opens with a session the API cannot be called for.
    /// </summary>
    /// <param name="context">The cookie being validated.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal static async Task DropWithoutCachedTokenAsync(CookieValidatePrincipalContext context, string scope)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await context
                .HttpContext
                .RequestServices
                .GetRequiredService<ITokenAcquisition>()
                .GetAccessTokenForUserAsync
                (
                    [scope],
                    user: context.Principal,
                    tokenAcquisitionOptions: new TokenAcquisitionOptions { CancellationToken = context.HttpContext.RequestAborted }
                )
                .ConfigureAwait(false);
        }
        catch (MicrosoftIdentityWebChallengeUserException)
        {
            context.RejectPrincipal();
            SignInPages.MarkLostToken(context.HttpContext);
        }
    }



    /// <summary>Signs the person out of the session cookie and of Entra, then back to the home page.</summary>
    internal static SignOutHttpResult SignOut()
    {
        return TypedResults.SignOut
        (
            new AuthenticationProperties { RedirectUri = "/" },
            [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]
        );
    }



    private static void AddEntra(IServiceCollection services, IConfiguration configuration)
    {
        var scope = configuration[ScopeKey]!;

        // The credential comes from the section: the managed identity in Azure, a user secret on a developer's machine.
        services
            .AddAuthentication(OpenIdConnectDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApp(configuration.GetSection(EntraSectionName))
            .EnableTokenAcquisitionToCallDownstreamApi([scope])
            .AddInMemoryTokenCaches();

        services.Configure<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme, options => KeepSessionOnServer(options, scope));
        services.AddSignInPages();

        // The session's lifetimes, and the record of who signed in.
        services.AddWebSession(scope);

        // Whether the person of a circuit has accepted the terms (ADR 0008 §6).
        services.AddScoped<TermsAcceptance>();

        services.AddAuthorization
        (
            options => options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build()
        );

        services.AddScoped<ITokenProvider>
        (
            provider => new SignedInUserToken
            (
                provider.GetRequiredService<AuthenticationStateProvider>(),
                provider.GetRequiredService<ITokenAcquisition>(),
                scope,
                provider.GetRequiredService<WebSessions>()
            )
        );
    }
}
