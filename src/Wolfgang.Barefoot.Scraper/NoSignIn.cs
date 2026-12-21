using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The sign-in of <c>bf-scraper</c> until Entra is connected: none. The API's <c>Auth:Mode</c> <c>Local</c>
/// signs every request in itself, and <c>None</c> answers every signed-in call with <c>401</c>
/// (docs/plans/api-foundation.md, choice A). The <c>Scraper</c> service principal of ADR 0005
/// replaces it.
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
