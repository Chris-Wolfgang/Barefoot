using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.ApiAccess;
using Wolfgang.Barefoot.Web.Components.Readiness;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;
using Wolfgang.Barefoot.Web.Presentation;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// Creates a search and changes one (Barefoot#65; DESIGN §12, Search editor). What the fields hold and
/// what is missing is <see cref="SearchDraft"/>; this loads, saves and activates.
/// </summary>
/// <remarks>
/// A save under way is the only one: a second click does nothing, so it cannot make a second search. Should
/// a create arrive and its answer be lost, saving again is refused by the name, which is unique (ADR 0012 §4).
/// </remarks>
public sealed partial class SearchEditor
{
    /// <summary>Set once the page is rendered; its first load is its own.</summary>
    private ApiLoad? _load;

    private IReadOnlyList<ResortResponse> _resorts = [];

    private IReadOnlyList<AirportResponse> _airports = [];

    /// <summary>The search as last read or saved; <see langword="null"/> for one not saved yet.</summary>
    private SearchResponse? _search;

    private SearchDraft? _draft;

    /// <summary>The search the page shows or is loading.</summary>
    private Guid? _shownId;

    /// <summary>Why the search could not be opened: the API's answer, or that none came.</summary>
    private Exception? _failure;

    /// <summary>The status whose rules the fields are checked against, from a save that was refused on.</summary>
    private SearchStatus? _checkedFor;

    /// <summary>
    /// What the API refused the last save with, when it is not about one field, or that no answer came
    /// (Barefoot#921): either way the fields keep what was typed.
    /// </summary>
    private Exception? _refusal;

    /// <summary>What the API refused about one field.</summary>
    private (string Field, string Message)? _refusedField;

    /// <summary>Whether the search was changed elsewhere, so that no save can succeed before a reload.</summary>
    private bool _isStale;

    private bool _isBusy;

    private string? _notice;

    /// <summary>Where the person was going when their unsaved changes held them back.</summary>
    private string? _leavingTo;

    private bool _mayLeave;



    /// <summary>The search to edit; <see langword="null"/> for a new one.</summary>
    [Parameter]
    public Guid? Id { get; set; }



    [Inject]
    private ApiClient.ApiClient Api { get; set; } = null!;



    [Inject]
    private NavigationManager Navigation { get; set; } = null!;



    private string Heading => Id is null
        ? "New search"
        : "Edit search";



    private SearchStatus Status => _search?.Status ?? SearchStatus.Draft;



    private bool HasChanges => _draft?.HasChanges == true;



    /// <summary>Whether what the form shows is what is stored.</summary>
    private bool IsStored => _search is not null && !HasChanges;



    /// <summary>What did not happen, for the refusal of a save or of an activation.</summary>
    private string NotDone => _checkedFor == Status
        ? "The search was not saved."
        : "The search was not activated.";



    /// <inheritdoc />
    protected override Task OnParametersSetAsync()
    {
        var isAnother = Id != _shownId;
        _shownId = Id;

        return isAnother && _load is not null
            ? ReloadAsync()
            : Task.CompletedTask;
    }



    /// <summary>
    /// What is wrong, by field: the first rule each breaks, once a save was refused, and what the API
    /// refused until the person changes something.
    /// </summary>
    private Dictionary<string, string> Errors(SearchDraft draft)
    {
        var errors = new Dictionary<string, string>(StringComparer.Ordinal);

        if (_refusedField is { } refused)
        {
            errors.Add(refused.Field, refused.Message);
        }

        if (_checkedFor is { } status)
        {
            foreach (var failure in draft.RefusalsFor(status))
            {
                errors.TryAdd(failure.Field, failure.Message);
            }
        }

        return errors;
    }



    private Task ReloadAsync()
    {
        return _load!.ReloadAsync();
    }



    /// <summary>
    /// Reads what the editor needs: the resorts, the airports, and the search or, for a new one, the
    /// person's Profile. <see cref="ApiLoad"/> runs it, never while the page is prerendered.
    /// </summary>
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        _search = null;
        _draft = null;
        _failure = null;
        _leavingTo = null;
        ClearAnswer();

        try
        {
            var resorts = WholeList.ReadAsync(page => Api.ReferenceData.ListResortsAsync(find: null, page, cancellationToken));
            var airports = WholeList.ReadAsync(page => Api.ReferenceData.ListAirportsAsync(find: null, page, cancellationToken));
            var opened = OpenAsync(cancellationToken);
            await Task.WhenAll(resorts, airports, opened).ConfigureAwait(true);

            // The answers may have come in just before a newer load started.
            cancellationToken.ThrowIfCancellationRequested();
            _resorts = await resorts.ConfigureAwait(true);
            _airports = await airports.ConfigureAwait(true);
            (_search, _draft) = await opened.ConfigureAwait(true);
        }
        catch (Exception failure) when (CallFailure.IsOfTheCall(failure, cancellationToken) && !CallFailure.IsReadiness(failure))
        {
            cancellationToken.ThrowIfCancellationRequested();
            _failure = failure;
        }
    }



    private async Task<(SearchResponse? Search, SearchDraft Draft)> OpenAsync(CancellationToken cancellationToken)
    {
        if (Id is not { } id)
        {
            return (null, SearchDraft.New(await Api.Users.GetCurrentAsync(cancellationToken).ConfigureAwait(true)));
        }

        var search = await Api.Searches.GetAsync(id, cancellationToken).ConfigureAwait(true);

        return (search, SearchDraft.Of(search.Definition));
    }



    private void ClearAnswer()
    {
        _checkedFor = null;
        _refusal = null;
        _refusedField = null;
        _isStale = false;
        _notice = null;
    }



    private void Changed()
    {
        _refusedField = null;
        _notice = null;
    }



    private Task SaveAsync()
    {
        return ChangeAsync(Status, SaveChangesAsync);
    }



    private Task ActivateAsync()
    {
        return ChangeAsync(SearchStatus.Active, SaveAndActivateAsync);
    }



    private async Task SaveChangesAsync(SearchDraft draft)
    {
        await StoreAsync(draft).ConfigureAwait(true);
        _notice = "Saved.";
    }



    private async Task SaveAndActivateAsync(SearchDraft draft)
    {
        var stored = IsStored
            ? _search!
            : await StoreAsync(draft).ConfigureAwait(true);

        _search = await Api.Searches.ActivateAsync(stored.Id, stored.Version, CancellationToken.None).ConfigureAwait(true);
        _notice = "The search is active: the next run looks it up.";
    }



    /// <summary>
    /// Runs one change at a time, once the fields meet the rules of <paramref name="status"/>, and shows
    /// what the API refuses, or that no answer came. A sign-in that is over goes to the layout.
    /// </summary>
    private async Task ChangeAsync(SearchStatus status, Func<SearchDraft, Task> change)
    {
        if (_isBusy || _draft is not { } draft)
        {
            return;
        }

        ClearAnswer();
        _checkedFor = status;

        if (draft.RefusalsFor(status).Count > 0)
        {
            return;
        }

        _isBusy = true;

        try
        {
            await change(draft).ConfigureAwait(true);
            _checkedFor = null;
        }
        catch (Exception failure) when (CallFailure.IsOfTheCall(failure, CancellationToken.None))
        {
            Show(failure);
        }
        finally
        {
            _isBusy = false;
        }
    }



    /// <summary>Creates the search, or saves its changes at the version it was read at.</summary>
    private async Task<SearchResponse> StoreAsync(SearchDraft draft)
    {
        var sent = draft.ToDefinition();
        var isNew = _search is null;
        var stored = _search is null
            ? await Api.Searches.CreateAsync(sent, ownerId: null, CancellationToken.None).ConfigureAwait(true)
            : await Api.Searches.UpdateAsync(_search.Id, _search.Version, sent, CancellationToken.None).ConfigureAwait(true);

        _search = stored;
        _draft = draft.AfterSaving(sent, stored.Definition);
        _leavingTo = null;

        if (isNew)
        {
            // The page takes the search's own address and keeps what it shows: nothing is read again.
            _shownId = stored.Id;
            _mayLeave = true;
            Navigation.NavigateTo("/searches/" + stored.Id.ToString(), replace: true);
        }

        return stored;
    }



    private void Show(Exception failure)
    {
        if (failure is not ApiCallException answer)
        {
            _refusal = failure;
        }
        else if (answer.Status == HttpStatusCode.PreconditionFailed)
        {
            _isStale = true;
        }
        else if (answer.Problem is { } problem && SearchFields.Of(problem.Code) is { } field)
        {
            _refusedField = (field, problem.Detail);
        }
        else
        {
            _refusal = answer;
        }
    }



    /// <summary>Holds a navigation back while there are changes that are not saved, and asks.</summary>
    private void KeepChanges(LocationChangingContext context)
    {
        if (HasChanges && !_mayLeave)
        {
            context.PreventNavigation();
            _leavingTo = context.TargetLocation;
        }

        _mayLeave = false;
    }



    private void Leave()
    {
        _mayLeave = true;
        Navigation.NavigateTo(_leavingTo!);
    }



    private void Stay()
    {
        _leavingTo = null;
    }
}
