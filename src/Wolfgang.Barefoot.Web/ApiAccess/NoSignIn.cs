using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// The token the web host sends until Entra is connected: none. The API's <c>Auth:Mode</c> <c>Local</c>
/// signs every request in itself, and <c>None</c> answers every signed-in call with <c>401</c>, as for
/// <c>bf</c>. The user's own token, acquired server-side (ADR 0005), replaces it.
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
