using Bunit;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.TermsOfUse;

/// <summary>
/// <see cref="TermsScript"/>: a browser that does not answer within the interop timeout leaves the
/// terms shown without the script, as one that cannot run it does (Barefoot#927).
/// </summary>
public sealed class TermsScriptTimeoutTests : BunitContext
{
    [Fact]
    public async Task OpenAsync_when_the_browser_does_not_answer_in_time_completes()
    {
        JSInterop
            .SetupModule(TermsScript.Module)
            .SetupVoid(TermsScript.OpenFunction, _ => true)
            .SetException(new TaskCanceledException("JS interop timed out"));

        var exception = await Record.ExceptionAsync
        (
            () => TermsScript.OpenAsync(JSInterop.JSRuntime, new ElementReference("terms"))
        );

        Assert.Null(exception);
    }



    [Fact]
    public async Task FocusPageAsync_when_the_browser_does_not_answer_in_time_completes()
    {
        JSInterop
            .SetupModule(TermsScript.Module)
            .SetupVoid(TermsScript.FocusPageFunction)
            .SetException(new TaskCanceledException("JS interop timed out"));

        var exception = await Record.ExceptionAsync(() => TermsScript.FocusPageAsync(JSInterop.JSRuntime));

        Assert.Null(exception);
    }
}
