using Microsoft.JSInterop;

namespace Wolfgang.Barefoot.Web.Components.Readiness;

/// <summary>
/// The time zone of the device a page is read on. The server cannot know it, so the browser is asked
/// for its IANA name, which it answers only once the page is interactive.
/// </summary>
internal static class BrowserTimeZone
{
    /// <summary>The script module that names the browser's time zone.</summary>
    internal const string Module = "./time-zone.js";

    /// <summary>The function of <see cref="Module"/> that answers the name.</summary>
    internal const string Function = "timeZone";



    /// <summary>
    /// Asks the browser. A name this server does not know, or a browser that does not answer, gives UTC.
    /// </summary>
    /// <param name="browser">The browser the page is shown in.</param>
    public static async Task<TimeZoneInfo> ReadAsync(IJSRuntime browser)
    {
        try
        {
            var module = await browser
                .InvokeAsync<IJSObjectReference>("import", Module)
                .ConfigureAwait(true);

            await using (module.ConfigureAwait(true))
            {
                var name = await module
                    .InvokeAsync<string?>(Function)
                    .ConfigureAwait(true);

                return name is not null && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone)
                    ? zone
                    : TimeZoneInfo.Utc;
            }
        }
        catch (JSException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (OperationCanceledException)
        {
            // No token is passed, so this is the interop timeout: the browser did not answer.
            return TimeZoneInfo.Utc;
        }
    }
}
