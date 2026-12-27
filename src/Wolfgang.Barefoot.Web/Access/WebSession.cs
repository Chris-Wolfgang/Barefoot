using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// How long the session cookie of <see cref="WebSignInMode.Entra"/> lasts (ADR 0005, Hardening): it slides
/// with each request of the person (<see cref="WebSessionServices.SlideOnActivity"/>) by <see cref="SessionLifetimeOptions.Idle"/>, and ends
/// <see cref="SessionLifetimeOptions.Absolute"/> after the sign-in, however busy the person is.
/// </summary>
/// <remarks>
/// The instant of the sign-in is a claim of the session (<see cref="SignedInAtClaim"/>), written when the
/// person signs in and only then: a renewed cookie keeps it, so activity never moves the absolute end.
/// </remarks>
internal static class WebSession
{
    /// <summary>The claim that holds when the session began, in seconds since 1970 (UTC).</summary>
    internal const string SignedInAtClaim = "barefoot_signed_in_at";

    /// <summary>The claim that holds the session's random id, so it can be ended alone (<see cref="WebSessions"/>).</summary>
    internal const string IdClaim = "barefoot_session";

    /// <summary>
    /// How old a cookie is when a request renews it. The framework waits for half its lifetime, after which
    /// a session could end at half of <see cref="SessionLifetimeOptions.Idle"/> without a request.
    /// </summary>
    internal static readonly TimeSpan RenewAfter = TimeSpan.FromMinutes(1);



    /// <summary>
    /// Applies the lifetimes to the cookie. The handlers the options already have keep running: the one that
    /// validates a cookie only once the lifetime allows the session.
    /// </summary>
    /// <param name="options">The options of the cookie scheme.</param>
    /// <param name="lifetimes">The configured lifetimes.</param>
    /// <param name="clock">The clock the lifetimes are measured on.</param>
    internal static void ApplyLifetimes(CookieAuthenticationOptions options, SessionLifetimeOptions lifetimes, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(lifetimes);
        ArgumentNullException.ThrowIfNull(clock);

        var signingIn = options.Events.OnSigningIn;
        var checkExpiration = options.Events.OnCheckSlidingExpiration;
        var validate = options.Events.OnValidatePrincipal;

        options.ExpireTimeSpan = lifetimes.Idle;
        options.SlidingExpiration = true;

        options.Events.OnSigningIn = context =>
        {
            Begin(context.Principal!, clock.GetUtcNow());

            return signingIn(context);
        };

        options.Events.OnCheckSlidingExpiration = context =>
        {
            context.ShouldRenew |= context.ElapsedTime >= RenewAfter;

            return checkExpiration(context);
        };

        options.Events.OnValidatePrincipal = context =>
        {
            if (IsWithin(context.Principal!, lifetimes.Absolute, clock.GetUtcNow()))
            {
                return validate(context);
            }

            // Not marked as a lost token: the person sees the site's own sign-in page (SignInPages).
            context.RejectPrincipal();

            return Task.CompletedTask;
        };
    }



    /// <summary>Writes into the person's identity that a session of their own begins now, replacing any earlier one.</summary>
    /// <param name="person">The person signing in.</param>
    /// <param name="now">The instant of the sign-in.</param>
    internal static void Begin(ClaimsPrincipal person, DateTimeOffset now)
    {
        var identity = (ClaimsIdentity)person.Identity!;

        foreach (var earlier in person.FindAll(claim => claim.Type is SignedInAtClaim or IdClaim).ToList())
        {
            earlier.Subject?.RemoveClaim(earlier);
        }

        identity.AddClaim(new Claim(SignedInAtClaim, now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64));
        identity.AddClaim(new Claim(IdClaim, Guid.NewGuid().ToString()));
    }



    /// <summary>
    /// Whether the session is younger than <paramref name="lifetime"/>. One that does not say when it began
    /// is not.
    /// </summary>
    /// <param name="person">The person of the session.</param>
    /// <param name="lifetime">How long the session may last from the sign-in.</param>
    /// <param name="now">The current instant.</param>
    internal static bool IsWithin(ClaimsPrincipal person, TimeSpan lifetime, DateTimeOffset now)
    {
        return long.TryParse(person.FindFirst(SignedInAtClaim)?.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && now.ToUnixTimeSeconds() - seconds < lifetime.TotalSeconds;
    }
}
