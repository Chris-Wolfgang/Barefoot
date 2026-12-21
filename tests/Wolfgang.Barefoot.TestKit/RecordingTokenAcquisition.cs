using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="ITokenAcquisition"/> that hands every person the same access token and records what it
/// was asked for, so a test can check the web host asks for the signed-in person's token on the API's
/// scope, or refuses as a cache without the person does. It acquires nothing for an application and answers no challenge.
/// </summary>
/// <param name="token">The access token to hand out.</param>
public sealed class RecordingTokenAcquisition(string token) : ITokenAcquisition
{
    /// <summary>The scopes of the last request for a person's token.</summary>
    public IReadOnlyList<string> Scopes { get; private set; } = [];

    /// <summary>The person of the last request for a person's token.</summary>
    public ClaimsPrincipal? User { get; private set; }

    /// <summary>The cancellation token of the last request for a person's token.</summary>
    public CancellationToken CancellationToken { get; private set; }

    /// <summary>When set, a request for a person's token is recorded and then refused with it.</summary>
    public Exception? Refusal { get; init; }



    /// <inheritdoc />
    public Task<string> GetAccessTokenForUserAsync(IEnumerable<string> scopes, string? authenticationScheme, string? tenantId = null, string? userFlow = null, ClaimsPrincipal? user = null, TokenAcquisitionOptions? tokenAcquisitionOptions = null)
    {
        ArgumentNullException.ThrowIfNull(scopes);

        Scopes = [.. scopes];
        User = user;
        CancellationToken = tokenAcquisitionOptions?.CancellationToken ?? CancellationToken.None;

        return Refusal is null
            ? Task.FromResult(token)
            : Task.FromException<string>(Refusal);
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task<AuthenticationResult> GetAuthenticationResultForUserAsync(IEnumerable<string> scopes, string? authenticationScheme, string? tenantId = null, string? userFlow = null, ClaimsPrincipal? user = null, TokenAcquisitionOptions? tokenAcquisitionOptions = null)
    {
        throw new NotSupportedException();
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task<string> GetAccessTokenForAppAsync(string scope, string? authenticationScheme, string? tenant = null, TokenAcquisitionOptions? tokenAcquisitionOptions = null)
    {
        throw new NotSupportedException();
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task<AuthenticationResult> GetAuthenticationResultForAppAsync(string scope, string? authenticationScheme, string? tenant = null, TokenAcquisitionOptions? tokenAcquisitionOptions = null)
    {
        throw new NotSupportedException();
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public void ReplyForbiddenWithWwwAuthenticateHeader(IEnumerable<string> scopes, MsalUiRequiredException msalServiceException, string? authenticationScheme, HttpResponse? httpResponse = null)
    {
        throw new NotSupportedException();
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public string GetEffectiveAuthenticationScheme(string? authenticationScheme)
    {
        throw new NotSupportedException();
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always.</exception>
    public Task ReplyForbiddenWithWwwAuthenticateHeaderAsync(IEnumerable<string> scopes, MsalUiRequiredException msalServiceException, HttpResponse? httpResponse = null)
    {
        throw new NotSupportedException();
    }
}
