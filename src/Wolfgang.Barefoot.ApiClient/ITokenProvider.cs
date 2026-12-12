namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Hands the client the bearer token for a call that needs a caller (ADR 0010 §6). The web host
/// passes one per user; the unattended hosts pass one for their own client credentials.
/// </summary>
public interface ITokenProvider
{
    /// <summary>
    /// The access token to send, without the <c>Bearer</c> scheme.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    ValueTask<string> GetTokenAsync(CancellationToken cancellationToken);
}
