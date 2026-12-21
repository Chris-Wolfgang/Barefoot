using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.StaticAssets;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Shows a person who is not signed in the site's own sign-in page (<see cref="SignInPage"/>), which
/// carries the not-affiliated statement (ADR 0009 §4), before Entra's. Only that page, its stylesheet
/// and the endpoint that starts the sign-in are open to them.
/// </summary>
/// <remarks>
/// The page is plain HTML with no script and no circuit, so the component hub and every other asset
/// stay behind the fallback policy. Its buttons are links, so no form post leaves the site and
/// the content security policy needs nothing for Entra.
/// </remarks>
internal static class SignInPages
{
    /// <summary>The path of the sign-in page.</summary>
    internal const string PagePath = "/sign-in";

    /// <summary>The path that sends a person to Entra.</summary>
    internal const string StartPath = "/authentication/sign-in";

    /// <summary>
    /// The query parameter of <see cref="StartPath"/> that has Entra ask which account to use, whoever is
    /// signed in to it already.
    /// </summary>
    internal const string ChooseAccountParameter = "chooseAccount";

    /// <summary>The page's stylesheet, in <c>wwwroot</c>.</summary>
    internal const string Stylesheet = "sign-in.css";

    private static readonly object LostTokenKey = new();



    /// <summary>
    /// Sends a person who is not signed in to <see cref="PagePath"/>. Call it after the sign-in is added.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    internal static void AddSignInPages(this IServiceCollection services)
    {
        services.Configure<AuthenticationOptions>(options => options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme);

        services.Configure<CookieAuthenticationOptions>
        (
            CookieAuthenticationDefaults.AuthenticationScheme,
            options =>
            {
                options.LoginPath = PagePath;
                options.ReturnUrlParameter = ReturnAddress.Parameter;

                var toPage = options.Events.OnRedirectToLogin;
                options.Events.OnRedirectToLogin = context => SendToSignInAsync(context, toPage);
            }
        );
    }



    /// <summary>Maps the page and the endpoint that starts the sign-in.</summary>
    /// <param name="app">The application.</param>
    internal static void MapSignInPages(this WebApplication app)
    {
        // Anonymous: it is what a person sees before they sign in. It shows nothing of the site's data.
        app
            .MapGet(PagePath, Page)
            .AllowAnonymous();

        // Anonymous: the person who starts a sign-in is not signed in yet. It only redirects to Entra.
        app
            .MapGet(StartPath, Start)
            .AllowAnonymous();
    }



    /// <summary>
    /// Maps the site's static assets, and opens the sign-in page's stylesheet, under each of its addresses, to a
    /// person who is not signed in. Every other asset stays behind the fallback policy.
    /// </summary>
    /// <param name="app">The application.</param>
    internal static void MapSiteAssets(this WebApplication app)
    {
        app.MapStaticAssets().Add
        (
            endpoint =>
            {
                // The build also makes compressed copies, whose path adds .gz or .br.
                // Stryker disable once Linq : each of these endpoints serves exactly one asset, so Any and All agree.
                var isStylesheet = endpoint
                    .Metadata
                    .OfType<StaticAssetDescriptor>()
                    .Any(asset => asset.AssetPath.StartsWith(Stylesheet, StringComparison.Ordinal));

                if (isStylesheet)
                {
                    // Anonymous: the sign-in page is unreadable without it.
                    endpoint.Metadata.Add(new AllowAnonymousAttribute());
                }
            }
        );
    }



    /// <summary>
    /// Notes that this request's session was dropped only because its API token is no longer cached, so that the
    /// person is sent straight to Entra: they are returning, and Entra signs them in without a prompt.
    /// </summary>
    /// <param name="context">The request.</param>
    internal static void MarkLostToken(HttpContext context)
    {
        context.Items[LostTokenKey] = LostTokenKey;
    }



    private static Results<RedirectHttpResult, RazorComponentResult<SignInPage>> Page(HttpContext context, string? returnUrl)
    {
        var address = ReturnAddress.LocalOrHome(returnUrl);

        return context.User.Identity?.IsAuthenticated == true
            ? TypedResults.LocalRedirect(address)
            : new RazorComponentResult<SignInPage>(new { ReturnUrl = address });
    }



    private static ChallengeHttpResult Start(string? returnUrl, bool chooseAccount = false)
    {
        var properties = new AuthenticationProperties { RedirectUri = ReturnAddress.LocalOrHome(returnUrl) };
        if (chooseAccount)
        {
            properties.SetParameter(OpenIdConnectParameterNames.Prompt, OpenIdConnectPrompt.SelectAccount);
        }

        return TypedResults.Challenge(properties, [OpenIdConnectDefaults.AuthenticationScheme]);
    }



    private static Task SendToSignInAsync(RedirectContext<CookieAuthenticationOptions> context, Func<RedirectContext<CookieAuthenticationOptions>, Task> toPage)
    {
        // Only a page can be come back to: a form post, such as Sign out, has no page at its address.
        if (!HttpMethods.IsGet(context.Request.Method))
        {
            context.RedirectUri = PagePath;
            return toPage(context);
        }

        return context.HttpContext.Items.ContainsKey(LostTokenKey)
            ? context.HttpContext.ChallengeAsync(OpenIdConnectDefaults.AuthenticationScheme)
            : toPage(context);
    }
}
