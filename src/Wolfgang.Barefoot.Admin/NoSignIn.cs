using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// The sign-in of <c>bf</c> until Entra is connected: none. The API's <c>Auth:Mode</c> <c>Local</c>
/// signs every request in itself, and <c>None</c> answers every signed-in call with <c>401</c>
/// (docs/plans/api-foundation.md, choice A). The <c>DigestSender</c> service principal and the
/// interactive sign-in of ADR 0005 replace it.
/// </summary>
internal sealed class NoSignIn : ITokenProvider
{
    /// <summary>The one instance; it holds nothing.</summary>
    public static readonly NoSignIn Instance = new();



    private NoSignIn()
    {
    }



    /// <inheritdoc />
    /// <returns>An empty token.</returns>
    public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        return ValueTask.FromResult(string.Empty);
    }
}
