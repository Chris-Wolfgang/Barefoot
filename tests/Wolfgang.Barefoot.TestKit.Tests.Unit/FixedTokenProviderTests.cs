namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class FixedTokenProviderTests
{
    [Fact]
    public async Task GetTokenAsync_when_asked_hands_out_the_token_and_counts_the_request()
    {
        var tokens = new FixedTokenProvider("the-token");

        Assert.Equal("the-token", await tokens.GetTokenAsync(CancellationToken.None));
        Assert.Equal("the-token", await tokens.GetTokenAsync(CancellationToken.None));
        Assert.Equal(2, tokens.Requests);
    }



    [Fact]
    public async Task GetTokenAsync_when_cancelled_throws_and_counts_nothing()
    {
        var tokens = new FixedTokenProvider("the-token");

        await Assert.ThrowsAsync<OperationCanceledException>(async () => await tokens.GetTokenAsync(new CancellationToken(canceled: true)));
        Assert.Equal(0, tokens.Requests);
    }
}
