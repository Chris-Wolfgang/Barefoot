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

    private readonly RunNotices _notices;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The runs and the searches they are made from.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="notices">What tells owners about the searches a run could not run in full.</param>
    public RunStarter
    (
        IRunStore store,
        ISettings settings,
        TimeProvider clock,
        RunNotices notices
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(notices);

        _store = store;
        _settings = settings;
        _clock = clock;
        _notices = notices;
    }



    /// <summary>
    /// Creates a run and its whole work list. A run that was left in progress is closed in the same
    /// save, as failed (<see cref="UnfinishedRun"/>), unless a worker is working on it at this moment.
    /// </summary>
    /// <remarks>
    /// Once the run is created, the owners of the searches it cannot run in full are told, and a
    /// search whose one-time window has passed is made inactive (DESIGN §4). Such a search is
    /// listed in this run, as skipped. A start that is refused or fails tells nobody.
    /// </remarks>
    /// <param name="request">What started the run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentException">The request does not say what started the run.</exception>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.InProgress"/>: a worker is on the run before this one: it holds a lease, or
    /// claimed work less than one lease length ago (ADR 0020).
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
        var leaseLength = await LeaseLengthAsync(cancellationToken).ConfigureAwait(false);
        var decision = RunStart.Decide(last is null ? null : LastRunOf(last), now, leaseLength);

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
        var earlierClosure = decision == RunStartDecision.CloseEarlierAndStart
            ? await ClosureOfAsync(last!, now, cancellationToken).ConfigureAwait(false)
            : null;

        var id = await _store
            .CreateAsync(NewRunOf(request, now, plan, earlierClosure), cancellationToken)
            .ConfigureAwait(false);

        // Only once the run is created: a start the store refuses (another start won the race) or
        // fails tells nobody and leaves every search active, so the next start still lists them.
        await _notices
            .TellOwnersAsync(searches, plan, now, cancellationToken)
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



    /// <summary>
    /// Puts the last run back in progress when it did not succeed (ADR 0019 §1, §2 and §4), ready to
    /// be continued with the work it still lacks. There is no time limit (§7).
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The run, or <see langword="null"/> when there is nothing to resume: the last run succeeded,
    /// or there is no run.
    /// </returns>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.InProgress"/>: a worker is on the run at this moment: it holds a lease, or
    /// claimed work less than one lease length ago (ADR 0020). Nothing is put back in the queue.
    /// </exception>
    public async Task<RunResponse?> ResumeAsync(CancellationToken cancellationToken)
    {
        var now = _clock.GetUtcNow();
        var last = await _store
            .ReadLastRunAsync(cancellationToken)
            .ConfigureAwait(false);

        if (last is null || !RunStart.CanResume(last.Status))
        {
            return null;
        }

        var leaseLength = await LeaseLengthAsync(cancellationToken).ConfigureAwait(false);

        if (last.Status == RunStatus.InProgress && RunStart.HasWorker(LastRunOf(last), now, leaseLength))
        {
            throw new ErrorCodeException(RunErrors.InProgress);
        }

        await _store
            .ReopenAsync(last.Id, now, cancellationToken)
            .ConfigureAwait(false);

        var work = await _store
            .ReadWorkAsync(last.Id, cancellationToken)
            .ConfigureAwait(false);

        return new RunResponse
        (
            last.Id,
            RunStatus.InProgress,
            work.CoveredSearchIds,
            await WorkerSettingsAsync(cancellationToken).ConfigureAwait(false)
        );
    }



    /// <summary>
    /// How the run that was left in progress ends when the new run closes it.
    /// </summary>
    private async Task<RunClosure> ClosureOfAsync
    (
        RunState earlier,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var work = await _store
            .ReadWorkAsync(earlier.Id, cancellationToken)
            .ConfigureAwait(false);

        return UnfinishedRun.ClosureOf(earlier, work, now);
    }



    /// <summary>
    /// What the run is created from. The earlier run it closes, if any, is the one the closure names.
    /// </summary>
    private static NewRun NewRunOf
    (
        StartRunRequest request,
        DateTimeOffset now,
        RunPlan plan,
        RunClosure? earlierClosure
    )
    {
        return new NewRun
        {
            Trigger = RunText.Within(request.Trigger, RunText.MaxNameLength),
            StartedUtc = now,
            EarlierRunToClose = earlierClosure?.RunId,
            EarlierRunClosure = earlierClosure,
            Searches = SearchesOf(plan),
            Expansion = plan.Expansion,
        };
    }



    private static LastRun LastRunOf(RunState run)
    {
        return new LastRun(run.Status, run.LatestLeaseExpiresUtc, run.LastClaimUtc);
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



    private async Task<TimeSpan> LeaseLengthAsync(CancellationToken cancellationToken)
    {
        var seconds = await _settings
            .GetAsync(RunSettings.LeaseSeconds, cancellationToken)
            .ConfigureAwait(false);

        return TimeSpan.FromSeconds(seconds);
    }
}
