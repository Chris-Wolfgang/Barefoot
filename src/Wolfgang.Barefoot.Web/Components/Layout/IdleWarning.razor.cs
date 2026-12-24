using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Wolfgang.Barefoot.Web.Components.Layout;

/// <summary>
/// The warning before an idle page is signed out (<see cref="IdleSignOut"/>): how long is left, and a button to
/// stay (WCAG 2.2.1). It draws itself alone, so the time counts down without drawing the page again.
/// </summary>
public sealed partial class IdleWarning
{
    private ElementReference _dialog;

    /// <summary>The time left; <see langword="null"/> while there is nothing to warn of.</summary>
    private TimeSpan? _left;

    /// <summary>Whether the warning has just been drawn, and is still to be made modal.</summary>
    private bool _opens;



    /// <summary>What the button does.</summary>
    [Parameter]
    [EditorRequired]
    public Func<Task> Stay { get; set; } = null!;



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    /// <summary>Shows the warning with the time left, or takes it away.</summary>
    /// <param name="left">The time left; <see langword="null"/> when there is nothing to warn of.</param>
    internal async Task ShowAsync(TimeSpan? left)
    {
        if (left is null && _left is not null)
        {
            // Closed before it is removed: that gives the focus back to where the person was.
            await IdleScript.CloseAsync(Browser, _dialog).ConfigureAwait(true);
        }

        _opens = left is not null && _left is null;
        _left = left;
        StateHasChanged();
    }



    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_opens)
        {
            return Task.CompletedTask;
        }

        _opens = false;

        return IdleScript.OpenAsync(Browser, _dialog);
    }



    private static string TextOf(TimeSpan left)
    {
        // Rounded up, so that it never says 0:00 while there is time.
        return TimeSpan
            .FromSeconds(Math.Ceiling(left.TotalSeconds))
            .ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }
}
