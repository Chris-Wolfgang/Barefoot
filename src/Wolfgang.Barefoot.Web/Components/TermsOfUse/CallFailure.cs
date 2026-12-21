using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Components.TermsOfUse;

/// <summary>Which failures of a call to the API are shown where it was made, and in what words.</summary>
internal static class CallFailure
{
    /// <summary>What is said when no answer of the API came: it cannot be reached, or something else answered.</summary>
    internal const string NoAnswer = "The site could not reach its own service. Try again in a moment.";



    /// <summary>
    /// Whether <paramref name="failure"/> is one that trying again can mend: the API answered with a failure,
    /// did not answer in time, could not be reached, or sent what is no answer of it. A <c>401</c> is not: it
    /// goes on to the layout, which sends the person to sign in again.
    /// </summary>
    /// <param name="failure">What the call threw.</param>
    /// <param name="cancellationToken">The call's token: a call that was stopped has not failed.</param>
    internal static bool IsOfTheCall(Exception failure, CancellationToken cancellationToken)
    {
        return failure switch
        {
            ApiCallException answer => answer.Status != HttpStatusCode.Unauthorized,
            OperationCanceledException => !cancellationToken.IsCancellationRequested,
            _ => failure is HttpRequestException or JsonException,
        };
    }



    /// <summary>Whether <paramref name="failure"/> is that the database is not ready, for which <see cref="ApiLoad"/> has screens.</summary>
    /// <param name="failure">What the call threw.</param>
    internal static bool IsReadiness(Exception failure)
    {
        return failure is ApiCallException answer && ApiLoad.Handles(answer);
    }



    /// <summary>What the person is told: the API's own words, or <see cref="NoAnswer"/>.</summary>
    /// <param name="failure">What the call threw.</param>
    internal static string DetailOf(Exception failure)
    {
        return (failure as ApiCallException)?.Problem?.Detail ?? NoAnswer;
    }



    /// <summary>The trace id that finds the failure in the API's log, or <see langword="null"/> when none came.</summary>
    /// <param name="failure">What the call threw.</param>
    internal static string? TraceIdOf(Exception failure)
    {
        return (failure as ApiCallException)?.Problem?.TraceId;
    }
}
