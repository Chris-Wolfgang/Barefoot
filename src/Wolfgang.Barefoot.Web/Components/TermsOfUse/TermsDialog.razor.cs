using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Wolfgang.Barefoot.Web.Components.TermsOfUse;

/// <summary>
/// Asks a person to accept the terms (ADR 0008 §6): Continue is disabled until the box is ticked, and
/// Decline signs them out. It closes only by one of the two.
/// </summary>
/// <remarks>
/// When accepting fails, the dialog stays, says why, and Continue tries again. A sign-in that is over goes on
/// to the layout, which sends the person to sign in again.
/// </remarks>
public sealed partial class TermsDialog : IDisposable
{
    private readonly CancellationTokenSource _left = new();

    private ElementReference _dialog;

    private bool _understood;

    private bool _saving;

    private Exception? _failure;



    /// <summary>Records that the person accepted the terms.</summary>
    [Parameter]
    [EditorRequired]
    public Func<CancellationToken, Task> Accept { get; set; } = null!;



    /// <summary>What happens once they are recorded.</summary>
    [Parameter]
    public EventCallback OnAccepted { get; set; }



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    /// <summary>Stops a call that is under way when the person leaves.</summary>
    public void Dispose()
    {
        _left.Cancel();

        // Stryker disable once Statement : a source with no timer holds nothing to free, so disposing it changes nothing a test can see.
        _left.Dispose();
    }



    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        return firstRender
            ? TermsScript.OpenAsync(Browser, _dialog)
            : Task.CompletedTask;
    }



    private async Task ContinueAsync()
    {
        // Continue stays enabled while the answer is saved, so the focus stays on it; a second press does nothing.
        if (!_understood || _saving)
        {
            return;
        }

        var token = _left.Token;
        _saving = true;
        _failure = null;

        try
        {
            await Accept(token).ConfigureAwait(true);
            await OnAccepted.InvokeAsync().ConfigureAwait(true);
        }
        catch (Exception failure) when (CallFailure.IsOfTheCall(failure, token))
        {
            _failure = failure;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The person left.
        }
        finally
        {
            _saving = false;
        }
    }
}
