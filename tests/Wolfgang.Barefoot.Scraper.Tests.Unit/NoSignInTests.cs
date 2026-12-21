namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="NoSignIn"/>: until Entra is connected, <c>bf-scraper</c> hands the client no token.
/// </summary>
public sealed class NoSignInTests
{
    [Fact]
    public async Task GetTokenAsync_when_called_gives_an_empty_token()
    {
        Assert.Empty(await NoSignIn.Instance.GetTokenAsync(CancellationToken.None));
    }
}
