using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Whether the person of this circuit has accepted the terms in force (ADR 0008 §6, Barefoot#59). One per
/// circuit, so the API is asked once however many pages the person opens in it: every query keeps the
/// serverless database awake (ADR 0001).
/// </summary>
/// <remarks>
/// Only <see cref="WebSignInMode.Entra"/> adds it. In the other modes nobody is signed in to the web host, so
/// there is nobody to accept, and <see cref="Components.TermsOfUse.TermsGate"/> lets every page through.
/// </remarks>
/// <param name="api">The API, called as the person.</param>
internal sealed class TermsAcceptance(ApiClient.ApiClient api)
{
    /// <summary>Whether they have accepted; <see langword="null"/> until the API has answered.</summary>
    internal bool? IsAccepted { get; private set; }



    /// <summary>
    /// The role the API last said the person holds; <see langword="null"/> until it has answered. Read from
    /// the same answer as <see cref="IsAccepted"/>, so a page that shows an Admin more asks the API nothing.
    /// </summary>
    internal UserRole? Role { get; private set; }



    /// <summary>Asks the API whether the person has accepted the terms in force.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a failure; <see cref="IsAccepted"/> stays as it was.</exception>
    internal async Task CheckAsync(CancellationToken cancellationToken)
    {
        var person = await PersonAsync(cancellationToken).ConfigureAwait(false);

        // The API's own judgement of the version in force, which also decides who may own a search.
        IsAccepted = person.CanOwnSearch;
        Role = person.Role;
    }



    /// <summary>Records that the person accepted the terms the site shows. Safe to repeat.</summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">
    /// The API answered with a failure, such as that another version is in force; <see cref="IsAccepted"/> stays as it was.
    /// </exception>
    internal async Task AcceptAsync(CancellationToken cancellationToken)
    {
        await api
            .Users
            .AcceptDisclaimerAsync(new AcceptDisclaimerRequest(Terms.CurrentVersion), cancellationToken)
            .ConfigureAwait(false);

        IsAccepted = true;
    }



    /// <summary>
    /// The person's row. The first page can come before <see cref="SignInRecorder"/> has made it, or after it
    /// failed to; the sign-in is then recorded here, which makes the row and is safe to repeat.
    /// </summary>
    private async Task<UserResponse> PersonAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await api
                .Users
                .GetCurrentAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ApiCallException answer) when (IsNotRecorded(answer))
        {
            return await api
                .Users
                .SignInAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }



    private static bool IsNotRecorded(ApiCallException answer)
    {
        return answer.Status == HttpStatusCode.NotFound
            && string.Equals(answer.Problem?.Code, UserErrors.NotFound.Name, StringComparison.Ordinal);
    }
}
