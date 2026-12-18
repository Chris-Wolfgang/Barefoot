using System.Globalization;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// Refuses a token issued before the caller's <i>sessions valid after</i> instant with
/// <c>401 auth.not_signed_in</c> (ADR 0005; API-CONVENTIONS, Authentication and authorization): once
/// an Admin has signed a person out everywhere, they have to sign in again to get their current roles.
/// </summary>
/// <remarks>
/// It sits on the data endpoints behind <see cref="Readiness.ReadinessGate"/>, so the instant is read
/// only from a database that is ready. A token is compared by its <c>iat</c> claim, whole seconds: one
/// issued in the second the person was signed out is refused too, and so is one whose <c>iat</c> is
/// not a whole number of seconds. A caller who is not signed in, who is not a person (no <c>oid</c>),
/// or whose sign-in carries no <c>iat</c> at all is let through without a read: the local sign-in
/// (<see cref="SignInMode.Local"/>) is made afresh for every request and is no token, so there is
/// nothing older to refuse.
/// </remarks>
internal sealed class SessionGate : IEndpointFilter
{
    /// <summary>Calls the endpoint, or refuses a token older than the caller's sessions.</summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: the token was issued before the caller's sessions
    /// became valid.
    /// </exception>
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var user = context.HttpContext.User;
        var issuedAt = user.FindFirst(CallerClaims.IssuedAt)?.Value;
        if (user.Identity?.IsAuthenticated == true
            && issuedAt is not null
            && Guid.TryParse(user.FindFirst(CallerClaims.ObjectId)?.Value, out var oid))
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            var validAfterUtc = await context
                .HttpContext
                .RequestServices
                .GetRequiredService<ISessionValidity>()
                .ValidAfterAsync(oid, context.HttpContext.RequestAborted)
                .ConfigureAwait(false);

            if (validAfterUtc is { } instant && !IssuedAfter(issuedAt, instant))
            {
                throw new ErrorCodeException(GeneralErrors.NotSignedIn);
            }
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await next(context).ConfigureAwait(false);
    }



    /// <summary>
    /// Whether <paramref name="issuedAt"/>, the token's <c>iat</c>, is a later second than the one
    /// <paramref name="validAfterUtc"/> falls in; <see langword="false"/> when it is not a whole number
    /// of seconds.
    /// </summary>
    internal static bool IssuedAfter(string issuedAt, DateTimeOffset validAfterUtc)
    {
        return long.TryParse(issuedAt, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            && seconds > validAfterUtc.ToUnixTimeSeconds();
    }
}
