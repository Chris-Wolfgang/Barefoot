using System.Globalization;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// The timeout's message reads the same on every machine, whatever its culture (Barefoot#917).
/// </summary>
public sealed class PageWaitsCultureTests
{
    [Theory]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    [InlineData("th-TH")]
    public async Task RunAsync_when_the_current_culture_is_not_invariant_still_formats_the_timeout_invariantly(string culture)
    {
        var limit = TimeSpan.FromSeconds(1.5);
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var timeout = await Assert.ThrowsAsync<TimeoutException>(() => RunOutOfTimeAsync(limit));

            Assert.Equal("Waited 1.5 s for the room list.", timeout.Message);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }



    private static Task<int> RunOutOfTimeAsync(TimeSpan limit)
    {
        var clock = TestClock.Create();
        var run = PageWaits.RunAsync("the room list", WaitForever, limit, clock, CancellationToken.None);

        clock.Advance(limit);

        return run;
    }



    private static Task<int> WaitForever(CancellationToken token)
    {
        var never = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        token.Register(() => never.TrySetCanceled(token));
        return never.Task;
    }
}
