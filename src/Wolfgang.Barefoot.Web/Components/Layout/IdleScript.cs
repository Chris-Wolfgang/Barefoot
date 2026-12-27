using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Components.Layout;

/// <summary>
/// Calls <c>wwwroot/session-activity.js</c>. A browser that cannot run it reports no activity, so its page is signed
/// out after the idle lifetime unless the person presses the button of the warning, which shows without it.
/// </summary>
internal static class IdleScript
{
    /// <summary>The script module.</summary>
    internal const string Module = "./session-activity.js";

    /// <summary>The function that starts reporting activity.</summary>
    internal const string StartFunction = "start";

    /// <summary>The function that reports activity at once.</summary>
    internal const string ReportFunction = "report";

    /// <summary>The function that makes the warning modal and moves the focus into it.</summary>
    internal const string OpenFunction = "open";

    /// <summary>The function that closes the warning and gives the focus back.</summary>
    internal const string CloseFunction = "close";



    /// <summary>Starts reporting activity; once per page, however often it is called.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="activity">The idle rule.</param>
    internal static Task StartAsync(IJSRuntime browser, SessionActivity activity)
    {
        return CallAsync(browser, StartFunction, activity.Idle.TotalMilliseconds, activity.ReportInterval.TotalMilliseconds);
    }



    /// <summary>Reports activity at once, which renews the session's cookie.</summary>
    /// <param name="browser">The browser.</param>
    internal static Task ReportAsync(IJSRuntime browser)
    {
        return CallAsync(browser, ReportFunction);
    }



    /// <summary>Makes <paramref name="dialog"/> modal and moves the focus into it.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="dialog">The warning, open already.</param>
    internal static Task OpenAsync(IJSRuntime browser, ElementReference dialog)
    {
        return CallAsync(browser, OpenFunction, dialog);
    }



    /// <summary>Closes <paramref name="dialog"/> and gives the focus back to where it was.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="dialog">The warning.</param>
    internal static Task CloseAsync(IJSRuntime browser, ElementReference dialog)
    {
        return CallAsync(browser, CloseFunction, dialog);
    }



    private static async Task CallAsync(IJSRuntime browser, string function, params object[] arguments)
    {
        try
        {
            var module = await browser
                .InvokeAsync<IJSObjectReference>("import", Module)
                .ConfigureAwait(true);

            await using (module.ConfigureAwait(true))
            {
                await module
                    .InvokeVoidAsync(function, arguments)
                    .ConfigureAwait(true);
            }
        }
        catch (Exception failure) when (failure is JSException or JSDisconnectedException or OperationCanceledException)
        {
            // The browser cannot run it, or is away: the server signs the page out all the same.
        }
    }
}
