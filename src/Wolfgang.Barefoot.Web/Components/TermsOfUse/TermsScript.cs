using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Wolfgang.Barefoot.Web.Components.TermsOfUse;

/// <summary>
/// Calls <c>wwwroot/terms-dialog.js</c>. A browser that cannot run it still shows the terms, as an open
/// dialog that is not modal: no page is behind it, so nothing is let through.
/// </summary>
internal static class TermsScript
{
    /// <summary>The script module.</summary>
    internal const string Module = "./terms-dialog.js";

    /// <summary>The function that makes the dialog modal and moves the focus into it.</summary>
    internal const string OpenFunction = "open";

    /// <summary>The function that moves the focus to the page's heading.</summary>
    internal const string FocusPageFunction = "focusPage";



    /// <summary>Makes <paramref name="dialog"/> modal and moves the focus into it.</summary>
    /// <param name="browser">The browser.</param>
    /// <param name="dialog">The dialog, open already.</param>
    internal static Task OpenAsync(IJSRuntime browser, ElementReference dialog)
    {
        return CallAsync(browser, OpenFunction, dialog);
    }



    /// <summary>Moves the focus, which left with the dialog, to the heading of the page that took its place.</summary>
    /// <param name="browser">The browser.</param>
    internal static Task FocusPageAsync(IJSRuntime browser)
    {
        return CallAsync(browser, FocusPageFunction);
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
        catch (JSException)
        {
            // The terms are shown without it.
        }
        catch (OperationCanceledException)
        {
            // No token is passed, so this is the interop timeout: the browser did not answer, and the
            // terms are shown without it.
        }
    }
}
