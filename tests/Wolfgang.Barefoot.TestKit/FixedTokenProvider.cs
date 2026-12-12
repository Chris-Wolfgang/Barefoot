using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="ITokenProvider"/> that hands out the same token every time and counts how often it
/// was asked, so a test can tell an anonymous call from a signed-in one.
/// </summary>
/// <param name="token">The token to hand out.</param>
public sealed class FixedTokenProvider(string token) : ITokenProvider
{
    /// <summary>How many times a token was asked for.</summary>
    public int Requests { get; private set; }



    /// <inheritdoc />
    public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Requests++;

        return ValueTask.FromResult(token);
    }
}
