using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Web.Components.Readiness;

/// <summary>
/// The page shown while the monthly free database allowance is used up (ADR 0001 §3): when the site
/// comes back, in UTC and in the viewer's own time, in the sentence the command-line tools print
/// (<see cref="FreeAllowance.UsedUp"/>), and a Retry button.
/// </summary>
/// <remarks>
/// The viewer's time zone is the browser's (<see cref="BrowserTimeZone"/>), asked once the page is
/// shown. The sentence is shown once the zone is known.
/// </remarks>
public sealed partial class AllowanceUsedUp
{
    /// <summary>The script module that names the browser's time zone.</summary>
    internal const string Module = BrowserTimeZone.Module;

    /// <summary>The function of <see cref="Module"/> that answers the name.</summary>
    internal const string TimeZoneFunction = BrowserTimeZone.Function;

    private TimeZoneInfo? _zone;



    /// <summary>The instant the allowance comes back, in any offset.</summary>
    [Parameter]
    [EditorRequired]
    public DateTimeOffset ResetsAtUtc { get; set; }



    /// <summary>What Retry does: run the page's calls again.</summary>
    [Parameter]
    public EventCallback OnRetry { get; set; }



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    private string? Sentence => _zone is null ? null : FreeAllowance.UsedUp(ResetsAtUtc, _zone);



    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _zone = await BrowserTimeZone.ReadAsync(Browser).ConfigureAwait(true);
        StateHasChanged();
    }

}
