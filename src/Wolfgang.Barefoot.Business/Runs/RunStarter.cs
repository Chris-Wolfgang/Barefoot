using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Starts a run (DESIGN §5; ADR 0019): decides whether one may start, plans what it covers and has
/// the store create it with its whole work list.
/// </summary>
public sealed class RunStarter
{
    /// <summary>What a search left out for a passed window is told.</summary>
    public const string WindowPassedReason = "The check-in window has passed.";

    /// <summary>What a search left out for want of an online resort is told.</summary>
    public const string NoResortOnlineReason = "The booking site lists none of its resorts.";

    private readonly IRunStore _store;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The runs and the searches they are made from.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    public RunStarter
    (
        IRunStore store,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _settings = settings;
        _clock = clock;
    }



    /// <summary>
    /// Creates a run and its whole work list. A run that was left in progress is closed as
    /// incomplete first, unless a worker is working on it at this moment.
    /// </summary>
    /// <param name="request">What started the run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentException">The request does not say what started the run.</exception>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.InProgress"/>: a worker holds a lease on the run before this one.
    /// </exception>
    public async Task<RunResponse> StartAsync(StartRunRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Trigger))
        {
            throw new ArgumentException("A run needs to say what started it.", nameof(request));
        }

        var now = _clock.GetUtcNow();
        var last = await _store
            .ReadLastRunAsync(cancellationToken)
            .ConfigureAwait(false);
        var decision = RunStart.Decide(last is null ? null : new LastRun(last.Status, last.LatestLeaseExpiresUtc), now);

        if (decision == RunStartDecision.Refuse)
        {
            throw new ErrorCodeException(RunErrors.InProgress);
        }

        var minimumLeadDays = await _settings
            .GetAsync(RunSettings.MinLeadDays, cancellationToken)
            .ConfigureAwait(false);
        var searches = await _store
            .ReadActiveSearchesAsync(cancellationToken)
            .ConfigureAwait(false);
        var plan = RunPlanner.Plan(searches, DateOnly.FromDateTime(now.UtcDateTime), minimumLeadDays);

        var id = await _store
            .CreateAsync
            (
                new NewRun
                {
                    Trigger = request.Trigger.Trim(),
                    StartedUtc = now,
                    EarlierRunToClose = decision == RunStartDecision.CloseEarlierAndStart ? last!.Id : null,
                    Searches = SearchesOf(plan),
                    Expansion = plan.Expansion,
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        return new RunResponse
        (
            id,
            RunStatus.InProgress,
            plan
                .Searches
                .Select(search => search.SearchId)
                .ToList(),
            await WorkerSettingsAsync(cancellationToken).ConfigureAwait(false)
        );
    }



    private static List<NewRunSearch> SearchesOf(RunPlan plan)
    {
        var covered = plan
            .Searches
            .Select(search => new NewRunSearch(search.SearchId, search.Window.First, search.Window.Last, SkipReason: null));
        var skipped = plan
            .Skipped
            .Select(search => new NewRunSearch(search.SearchId, search.Window.First, search.Window.Last, ReasonOf(search.Kind)));

        return covered
            .Concat(skipped)
            .ToList();
    }



    private static string ReasonOf(SkipKind kind)
    {
        return kind == SkipKind.WindowPassed
            ? WindowPassedReason
            : NoResortOnlineReason;
    }



    private async Task<WorkerSettings> WorkerSettingsAsync(CancellationToken cancellationToken)
    {
        var delay = await _settings
            .GetAsync(RunSettings.PolitenessDelayMs, cancellationToken)
            .ConfigureAwait(false);
        var jitter = await _settings
            .GetAsync(RunSettings.PolitenessJitterMs, cancellationToken)
            .ConfigureAwait(false);

        return new WorkerSettings(delay, jitter);
    }
}
