using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary>
/// <see cref="NoSignIn"/>: until Entra is connected, the web host hands the client no token.
/// </summary>
public sealed class NoSignInTests
{
    [Fact]
    public async Task GetTokenAsync_when_called_gives_an_empty_token()
    {
        Assert.Empty(await NoSignIn.Instance.GetTokenAsync(CancellationToken.None));
    }
}
