using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// The token of <see cref="WebSignInMode.Entra"/>: the API access token of the person signed in to this
/// circuit, acquired on the server from the token cache (ADR 0005). It never reaches browser script.
/// </summary>
/// <remarks>
/// One per circuit, so it reads that circuit's person. The client asks for it on each call that needs a
/// caller and sends it as <c>Authorization: Bearer</c>.
/// </remarks>
/// <param name="authentication">Who is signed in to this circuit.</param>
/// <param name="tokens">Acquires the token from the cache, refreshing it when it has expired.</param>
/// <param name="scope">The API's delegated scope (<see cref="WebSignIn.ScopeKey"/>).</param>
/// <param name="sessions">
/// Says when the circuit's session is over, as the circuit outlives its cookie; <see langword="null"/> asks nothing.
/// </param>
internal sealed class SignedInUserToken(AuthenticationStateProvider authentication, ITokenAcquisition tokens, string scope, WebSessions? sessions = null) : ITokenProvider
{
    /// <inheritdoc />
    /// <exception cref="SessionOverException">The session was ended or reached its idle or absolute lifetime.</exception>
    /// <exception cref="MicrosoftIdentityWebChallengeUserException">No token can be had without a prompt.</exception>
    public async ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        var state = await authentication
            .GetAuthenticationStateAsync()
            .ConfigureAwait(false);

        if (sessions?.IsOver(state.User) == true)
        {
            throw new SessionOverException();
        }

        return await tokens
            .GetAccessTokenForUserAsync
            (
                [scope],
                user: state.User,
                tokenAcquisitionOptions: new TokenAcquisitionOptions { CancellationToken = cancellationToken }
            )
            .ConfigureAwait(false);
    }
}
