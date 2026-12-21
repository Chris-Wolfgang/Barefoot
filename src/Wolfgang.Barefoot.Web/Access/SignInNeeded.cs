using System.Net;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>Tells a failure that signing in again mends from every other failure of a page.</summary>
internal static class SignInNeeded
{
    /// <summary>
    /// Whether the person has to sign in again after <paramref name="failure"/>: their session is over, no
    /// API token can be had for them without a prompt, or the API answered <c>401</c>, as it does after an
    /// Admin signed them out everywhere (ADR 0005).
    /// </summary>
    /// <param name="failure">What a page failed with.</param>
    internal static bool After(Exception failure)
    {
        return IsOfTheSession(failure) || Cause(failure) is ApiCallException { Status: HttpStatusCode.Unauthorized };
    }



    /// <summary>
    /// Whether <paramref name="failure"/> comes from the session itself, before the API was called. Its
    /// text can hold what Entra said about the person, so it is not logged.
    /// </summary>
    /// <param name="failure">What a page failed with.</param>
    internal static bool IsOfTheSession(Exception failure)
    {
        return Cause(failure) is SessionOverException || IsLostToken(failure);
    }



    /// <summary>Whether <paramref name="failure"/> is that no API token can be had for the person without a prompt.</summary>
    /// <param name="failure">What a page failed with.</param>
    internal static bool IsLostToken(Exception failure)
    {
        return Cause(failure) is MicrosoftIdentityWebChallengeUserException;
    }



    // Blazor hands over a load that failed before it awaited anything wrapped in an AggregateException.
    private static Exception Cause(Exception failure)
    {
        return failure is AggregateException { InnerExceptions: [var only] } ? Cause(only) : failure;
    }
}
