using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Adds what the session of <see cref="WebSignInMode.Entra"/> does beyond signing in: it ends by the
/// configured lifetimes (<see cref="WebSession"/>, <see cref="SessionActivity"/>) or when it is ended (<see cref="WebSessions"/>), and the API records who signed in
/// (<see cref="SignInRecorder"/>).
/// </summary>
internal static class WebSessionServices
{
    /// <summary>
    /// Adds the lifetimes, the ended sessions and the recording to the cookie and OIDC schemes. Call it once both schemes and
    /// the cookie's own handlers (<see cref="WebSignIn.KeepSessionOnServer"/>) are configured: it runs
    /// around the handlers that are there and replaces none.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    /// <param name="scope">The API's delegated scope.</param>
    public static IServiceCollection AddWebSession(this IServiceCollection services, string scope)
    {
        services.AddSingleton
        (
            provider => new SignInRecorder
            (
                provider.GetRequiredService<IHttpClientFactory>(),
                provider.GetRequiredService<TimeProvider>(),
                provider
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger<SignInRecorder>(),
                provider
                    .GetRequiredService<IHostApplicationLifetime>()
                    .ApplicationStopping
            )
        );

        services.AddSingleton
        (
            provider => new WebSessions
            (
                provider
                    .GetRequiredService<IOptions<SessionLifetimeOptions>>()
                    .Value,
                provider.GetRequiredService<TimeProvider>(),
                provider
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger<WebSessions>()
            )
        );

        services
            .AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .PostConfigure<IOptions<SessionLifetimeOptions>, TimeProvider, SignInRecorder, WebSessions>
            (
                (options, lifetimes, clock, recorder, sessions) =>
                {
                    RecordWhenDue(options, recorder, scope);
                    WebSession.ApplyLifetimes(options, lifetimes.Value, clock);
                    SlideOnActivity(options, sessions);
                    RefuseEnded(options, sessions);
                }
            );

        services
            .AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
            .PostConfigure<SignInRecorder>((options, recorder) => RecordSignIns(options, recorder, scope));

        return services;
    }



    /// <summary>
    /// Records each sign-in once it is complete. The ticket is received after Microsoft.Identity.Web has
    /// redeemed the code, cached the token and named the account in the person's claims, and before the
    /// session cookie is written.
    /// </summary>
    /// <param name="options">The options of the OIDC scheme.</param>
    /// <param name="recorder">Records the sign-in.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal static void RecordSignIns(OpenIdConnectOptions options, SignInRecorder recorder, string scope)
    {
        var received = options.Events.OnTicketReceived;

        options.Events.OnTicketReceived = async context =>
        {
            await received(context).ConfigureAwait(false);

            // A handler before this one may have refused the sign-in or answered it itself.
            if (IsUnanswered(context.Result) && context.Principal is { } person)
            {
                await recorder
                    .RecordAsync(person, TokensOf(context.HttpContext), scope)
                    .ConfigureAwait(false);
            }
        };
    }



    /// <summary>
    /// Has a request of a person whose sign-in is not recorded yet start the call again, once the handlers
    /// before it have let the session through.
    /// </summary>
    /// <param name="options">The options of the cookie scheme.</param>
    /// <param name="recorder">Records the sign-in.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal static void RecordWhenDue(CookieAuthenticationOptions options, SignInRecorder recorder, string scope)
    {
        var validate = options.Events.OnValidatePrincipal;

        options.Events.OnValidatePrincipal = async context =>
        {
            await validate(context).ConfigureAwait(false);

            // The browser's reports of activity never call the API (ADR 0001).
            if (context.Principal is { } person && !SessionActivity.IsOfTheReport(context.Request))
            {
                await recorder
                    .RecordIfDueAsync(person, TokensOf(context.HttpContext), scope)
                    .ConfigureAwait(false);
            }
        };
    }



    /// <summary>
    /// Has the cookie slide only when the person uses the site, and notes that they do, so the cookie and the
    /// open pages (<see cref="SessionActivity"/>) end by the same activity. A report from an open page always
    /// renews the cookie; any other request does when the handlers before this one say it is due.
    /// </summary>
    /// <param name="options">The options of the cookie scheme.</param>
    /// <param name="sessions">The sessions.</param>
    internal static void SlideOnActivity(CookieAuthenticationOptions options, WebSessions sessions)
    {
        var signingIn = options.Events.OnSigningIn;
        var checkExpiration = options.Events.OnCheckSlidingExpiration;

        // Signing in is the first use of the session those handlers begin.
        options.Events.OnSigningIn = async context =>
        {
            await signingIn(context).ConfigureAwait(false);

            sessions.Activity.Record(context.Principal!);
        };

        options.Events.OnCheckSlidingExpiration = async context =>
        {
            await checkExpiration(context).ConfigureAwait(false);

            context.ShouldRenew = (context.ShouldRenew || SessionActivity.IsOfTheReport(context.Request))
                && SessionActivity.IsByPerson(context.Request)
                && sessions.Touch(context.Principal!);
        };
    }



    /// <summary>
    /// Refuses the cookie of a session that is over, such as one that was ended, before any other check: the token
    /// cache may still hold the person, so that check alone would let the cookie through. The person is shown the sign-in page,
    /// or is sent straight to Entra when only the session's token was lost (<see cref="SignInPages.MarkLostToken"/>).
    /// </summary>
    /// <param name="options">The options of the cookie scheme.</param>
    /// <param name="sessions">The sessions.</param>
    internal static void RefuseEnded(CookieAuthenticationOptions options, WebSessions sessions)
    {
        var validate = options.Events.OnValidatePrincipal;

        options.Events.OnValidatePrincipal = context =>
        {
            var person = context.Principal!;
            if (!sessions.IsOver(person))
            {
                return validate(context);
            }

            if (sessions.HasLostToken(person))
            {
                SignInPages.MarkLostToken(context.HttpContext);
            }

            context.RejectPrincipal();

            return Task.CompletedTask;
        };
    }



    /// <summary>Whether no handler has answered yet. The framework declares the result never null, but it is until one has.</summary>
    /// <param name="result">The result of the event.</param>
    private static bool IsUnanswered(HandleRequestResult? result)
    {
        return result is null;
    }



    private static ITokenAcquisition TokensOf(HttpContext context)
    {
        return context
            .RequestServices
            .GetRequiredService<ITokenAcquisition>();
    }
}
