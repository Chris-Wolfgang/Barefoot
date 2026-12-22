using System.Runtime.CompilerServices;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// What a verb opened is kept and closed when the process is done with it.
/// </summary>
public sealed class OpenedSitesTests
{
    [Fact]
    public async Task DisposeAsync_when_two_things_were_opened_closes_both()
    {
        var opened = new OpenedSites();
        var first = await opened.OpenAsync(_ => Task.FromResult(new MemoryStream()), CancellationToken.None);
        var second = await opened.OpenAsync(_ => Task.FromResult(new MemoryStream()), CancellationToken.None);

        Assert.True(first.CanRead);

        await opened.DisposeAsync();

        Assert.False(first.CanRead);
        Assert.False(second.CanRead);
    }



    [Fact]
    public async Task OpenAsync_when_opening_hands_the_stop_to_the_opener()
    {
        await using var opened = new OpenedSites();
        using var stop = new CancellationTokenSource();
        var handed = new StrongBox<CancellationToken>(CancellationToken.None);

        await using var stream = await opened.OpenAsync
        (
            token =>
            {
                handed.Value = token;

                return Task.FromResult(new MemoryStream());
            },
            stop.Token
        );

        Assert.Equal(stop.Token, handed.Value);
    }
}
