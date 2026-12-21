using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Components.TermsOfUse;

/// <summary>
/// Shows a page only to a person who has accepted the terms in force, and asks the others with
/// <see cref="TermsDialog"/> (ADR 0008 §6, Barefoot#59).
/// </summary>
/// <remarks>
/// <para>
/// The API is asked once per circuit (<see cref="TermsAcceptance"/>), by <see cref="ApiLoad"/>: never during
/// a prerender, and with its screens while the database is not ready. The page is not rendered until the
/// answer is yes, so it asks the API nothing before then either.
/// </para>
/// <para>
/// It fails closed. While the answer is not known no page is shown: the person sees why, and Retry. A
/// sign-in that is over sends them to sign in again, as it does from a page.
/// </para>
/// </remarks>
public sealed partial class TermsGate
{
    /// <summary>What the API says of the person; <see langword="null"/> where nobody signs in to the web host.</summary>
    private TermsAcceptance? _terms;

    private ApiLoad _load = null!;

    private Exception? _failure;

    /// <summary>Whether the page has just taken the dialog's place, and is still to be given the focus.</summary>
    private bool _focusesPage;



    /// <summary>The page.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }



    [Inject]
    private IServiceProvider Services { get; set; } = null!;



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _terms = Services.GetService<TermsAcceptance>();
    }



    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusesPage)
        {
            _focusesPage = false;
            await TermsScript.FocusPageAsync(Browser).ConfigureAwait(true);
        }
    }



    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        _failure = null;

        try
        {
            await _terms!.CheckAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception failure) when (CallFailure.IsOfTheCall(failure, cancellationToken) && !CallFailure.IsReadiness(failure))
        {
            _failure = failure;
        }

        // The page, or the dialog, takes the place of ApiLoad, which redraws only itself.
        StateHasChanged();
    }



    private void OpenPage()
    {
        _focusesPage = true;
    }
}
