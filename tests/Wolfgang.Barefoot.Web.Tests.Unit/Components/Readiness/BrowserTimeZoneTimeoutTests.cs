using Bunit;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Readiness;

/// <summary>
/// <see cref="BrowserTimeZone"/>: a browser that does not answer within the interop timeout gives UTC,
/// as its summary promises (Barefoot#927).
/// </summary>
public sealed class BrowserTimeZoneTimeoutTests : BunitContext
{
    [Fact]
    public async Task ReadAsync_when_the_browser_does_not_name_its_zone_in_time_gives_UTC()
    {
        JSInterop
            .SetupModule(BrowserTimeZone.Module)
            .Setup<string?>(BrowserTimeZone.Function)
            .SetException(new TaskCanceledException("JS interop timed out"));

        var zone = await BrowserTimeZone.ReadAsync(JSInterop.JSRuntime);

        Assert.Equal(TimeZoneInfo.Utc, zone);
    }
}
