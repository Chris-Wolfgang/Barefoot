using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// Moves a search between Draft, Active and Inactive, and deletes a Draft that never ran (DESIGN §4;
/// Barefoot#71). Every call says whose searches the caller sees and the version they read; a search
/// they may not see is answered as one that does not exist.
/// </summary>
/// <remarks>
/// A search becomes Active from Draft or Inactive once its definition is complete and its owner has
/// fewer Active searches than <see cref="RunSettings.MaxActiveSearchesPerUser"/>; it becomes Inactive
/// only from Active. Asking for the status a search already has changes nothing. A search made Active
/// with a check-in window a run can still search puts right the issue that said its window had passed.
/// </remarks>
public sealed class SearchLifecycle
{
    private readonly ISearchStore _store;

    private readonly IIssueStore _issues;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored searches.</param>
    /// <param name="issues">Where the issue that says a search's window passed is put right.</param>
    /// <param name="settings">The settings, for the limit of Active searches and the minimum lead.</param>
    /// <param name="clock">The clock, for how far ahead a check-in may be.</param>
    public SearchLifecycle
    (
        ISearchStore store,
        IIssueStore issues,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(issues);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _issues = issues;
        _settings = settings;
        _clock = clock;
    }



    /// <summary>
    /// Makes a Draft or Inactive search Active, so the next run includes it. When a run can still search
    /// its check-in window, its open issue that said the window had passed is put right at once
    /// (DESIGN §12; Barefoot#938).
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="SearchStateErrors.NotFound"/>; <see cref="PreconditionErrors.Failed"/>: the search changed
    /// since it was read; a rule of <see cref="SearchEntry.RequireComplete"/> the definition breaks;
    /// <see cref="SearchStateErrors.ActiveLimitReached"/>.
    /// </exception>
    public async Task<SearchResponse> ActivateAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var current = await CurrentAsync(searchId, version, visibility, cancellationToken).ConfigureAwait(false);

        if (current.Status == SearchStatus.Active)
        {
            return current;
        }

        var now = _clock.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        SearchEntry.RequireComplete(current.Definition, today);

        var limit = await _settings
            .GetAsync(RunSettings.MaxActiveSearchesPerUser, cancellationToken)
            .ConfigureAwait(false);
        var active = await _store.CountActiveAsync(current.OwnerId, cancellationToken).ConfigureAwait(false);

        if (active >= limit)
        {
            throw new ErrorCodeException(SearchStateErrors.ActiveLimitReached, limit);
        }

        var activated = await SetStatusAsync(current, SearchStatus.Active, visibility, cancellationToken).ConfigureAwait(false);

        await ResolveWindowPassedAsync(activated, today, now, cancellationToken).ConfigureAwait(false);

        return activated;
    }



    /// <summary>
    /// Makes an Active search Inactive, so runs leave it out and its results are kept.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="SearchStateErrors.NotFound"/>; <see cref="PreconditionErrors.Failed"/>: the search changed
    /// since it was read; <see cref="SearchStateErrors.StatusConflict"/>: the search is a Draft.
    /// </exception>
    public async Task<SearchResponse> DeactivateAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var current = await CurrentAsync(searchId, version, visibility, cancellationToken).ConfigureAwait(false);

        if (current.Status == SearchStatus.Inactive)
        {
            return current;
        }

        if (current.Status != SearchStatus.Active)
        {
            throw new ErrorCodeException(SearchStateErrors.StatusConflict, searchId, current.Status, "deactivated");
        }

        return await SetStatusAsync(current, SearchStatus.Inactive, visibility, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Deletes a Draft that never ran, with what it names.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="SearchStateErrors.NotFound"/>; <see cref="PreconditionErrors.Failed"/>: the search changed
    /// since it was read; <see cref="SearchStateErrors.NotDeletable"/>: it is not a Draft, or it has run.
    /// </exception>
    public async Task DeleteAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var outcome = await _store.DeleteAsync(searchId, version, visibility, cancellationToken).ConfigureAwait(false);

        Refuse(outcome, searchId);
    }



    /// <summary>
    /// Throws the refusal of a write that stored nothing; a write that stored passes.
    /// </summary>
    /// <param name="outcome">What the store answered.</param>
    /// <param name="searchId">The search written.</param>
    /// <exception cref="ErrorCodeException">The refusal.</exception>
    /// <exception cref="InvalidOperationException">The store answered with an outcome a change of status never gives.</exception>
    internal static void Refuse(SearchWriteOutcome outcome, Guid searchId)
    {
        switch (outcome)
        {
            case SearchWriteOutcome.Stored:
                return;
            case SearchWriteOutcome.NotFound:
                throw new ErrorCodeException(SearchStateErrors.NotFound, searchId);
            case SearchWriteOutcome.Stale:
                throw new ErrorCodeException(PreconditionErrors.Failed);
            case SearchWriteOutcome.StatusConflict:
                throw new ErrorCodeException(SearchStateErrors.NotDeletable, searchId);
            default:
                throw new InvalidOperationException($"The store answered a change of status with {outcome}, which it does not give.");
        }
    }



    /// <summary>
    /// The search as it is now, refused when it is not seen or not at the version read.
    /// </summary>
    /// <exception cref="ErrorCodeException"><see cref="SearchStateErrors.NotFound"/> or <see cref="PreconditionErrors.Failed"/>.</exception>
    private async Task<SearchResponse> CurrentAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var current = await _store.FindAsync(searchId, visibility, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(SearchStateErrors.NotFound, searchId);

        if (current.Version != version)
        {
            throw new ErrorCodeException(PreconditionErrors.Failed);
        }

        return current;
    }



    /// <summary>
    /// Puts right the issue that said the search's one-time window had passed, when a run started
    /// <paramref name="today"/> would search its window. A window that has still passed leaves the issue
    /// open. The run-start sweep of <see cref="Runs.RunNotices"/> is the backstop: it puts the issue
    /// right when the search runs, should this call not have.
    /// </summary>
    private async Task ResolveWindowPassedAsync
    (
        SearchResponse search,
        DateOnly today,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var minimumLeadDays = await _settings
            .GetAsync(RunSettings.MinLeadDays, cancellationToken)
            .ConfigureAwait(false);
        var window = SearchValidator.BuildWindow(search.Definition);

        if (WindowResolver.Resolve(window, today, minimumLeadDays) is null)
        {
            return;
        }

        await _issues
            .ResolveAsync(IssueKind.WindowPassed, search.Id, now, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Stores the status and gives the search as stored.
    /// </summary>
    private async Task<SearchResponse> SetStatusAsync
    (
        SearchResponse current,
        SearchStatus status,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var written = await _store
            .SetStatusAsync(current.Id, current.Version, status, visibility, cancellationToken)
            .ConfigureAwait(false);

        Refuse(written.Outcome, current.Id);

        return written.Search!;
    }
}
