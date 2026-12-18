using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// What a search would add to a run, worked out before it is saved (DESIGN §12, Search editor;
/// Barefoot#69, #66): the dates its window resolves to today, and the lookups and minutes it adds,
/// planned by <see cref="RunPlanner"/> as a run would plan it, so the footer and the run cannot
/// disagree.
/// </summary>
/// <remarks>
/// The minutes are the most recent run's seconds per lookup times the lookups; with no such run
/// yet, the pause between two lookups and its random part (owner's decision, 2026-12-18).
/// Barefoot#812 is to average more runs.
/// </remarks>
public sealed class SearchPreview : ISearchPreviewService
{
    /// <summary>How many of the latest runs are looked at for one with an average: the run in progress has none.</summary>
    private const int RunsLookedAt = 5;

    private const decimal MillisecondsPerSecond = 1000m;

    private static readonly Expansion Nothing = new([], [], []);

    private readonly ISearchPreviewStore _store;

    private readonly IRunMonitorStore _runs;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The resorts a definition names.</param>
    /// <param name="runs">The past runs, for how long a lookup takes.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    public SearchPreview
    (
        ISearchPreviewStore store,
        IRunMonitorStore runs,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _runs = runs;
        _settings = settings;
        _clock = clock;
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// What <see cref="SearchEntry.Of"/> refuses for a Draft, as creating the search would;
    /// <see cref="SearchStateErrors.ChoiceUnknown"/>: a resort it names does not exist.
    /// </exception>
    public async Task<SearchPreviewResponse> PreviewAsync(SearchDefinition definition, CancellationToken cancellationToken)
    {
        var entry = SearchEntry.Of(definition, SearchStatus.Draft);
        var resorts = await _store
            .ReadResortsAsync(entry.ResortIds, cancellationToken)
            .ConfigureAwait(false);

        if (entry.ResortIds.Except(resorts.Select(resort => resort.ResortId)).ToList() is [var unknown, ..])
        {
            throw new ErrorCodeException(SearchStateErrors.ChoiceUnknown, nameof(SearchDefinition.ResortIds), unknown);
        }

        var minimumLeadDays = await _settings
            .GetAsync(RunSettings.MinLeadDays, cancellationToken)
            .ConfigureAwait(false);
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        var window = WindowOf(entry);
        var dates = window is null ? null : WindowResolver.Resolve(window, today, minimumLeadDays);
        var cost = SearchCost.OfExpansion
        (
            // A run plans nothing for a window that has passed.
            window is null
                ? Nothing
                : RunPlanner.Plan([ActiveOf(entry, window, resorts)], today, minimumLeadDays).Expansion
        );
        var secondsPerLookup = await SecondsPerLookupAsync(cancellationToken).ConfigureAwait(false);

        return new SearchPreviewResponse
        (
            dates?.First,
            dates?.Last,
            WindowPassed: window is not null && dates is null,
            cost.ResortCount,
            cost.CheckInCount,
            cost.RoomLookupCount,
            cost.AirportCount,
            cost.FlightLookupCount,
            secondsPerLookup,
            cost.MinutesAt(secondsPerLookup),
            resorts
                .Where(resort => !resort.IsOnline)
                .Select(NameOf)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList()
        );
    }



    /// <summary>
    /// The check-in window of a Draft, or <see langword="null"/> while it is left out or incomplete.
    /// <see cref="SearchEntry.Of"/> has refused any part of it that is wrong.
    /// </summary>
    private static CheckInWindow? WindowOf(SearchDefinition entry)
    {
        var leftOut = SearchValidator
            .Validate(entry)
            .Any(failure => failure.Code == SearchErrors.WindowIncomplete || failure.Code == SearchErrors.WindowKindUnknown);

        return leftOut ? null : SearchValidator.BuildWindow(entry);
    }



    /// <summary>The search as a run would read it once it is active.</summary>
    private static ActiveSearch ActiveOf(SearchDefinition entry, CheckInWindow window, IReadOnlyList<PreviewResort> resorts)
    {
        // A Draft may have only one of a cabin and an airport yet: flights are looked up with both.
        var flown = entry.Cabin is not null && entry.DepartureAirportIds.Count > 0;

        return new ActiveSearch
        {
            SearchId = Guid.Empty,
            Resorts = resorts
                .Select(resort => new ActiveSearchResort(resort.ResortId, resort.GatewayAirportId, resort.IsOnline))
                .ToList(),
            Window = window,

            // A Draft may have no nights yet; how many lookups a search makes does not depend on them.
            NightCount = Math.Max(1, entry.NightCount),
            AdultCount = entry.AdultCount,
            ChildCount = entry.ChildCount,
            InfantCount = entry.InfantCount,
            RunOrder = entry.RunOrder,
            Cabin = flown ? entry.Cabin : null,
            DepartureAirportIds = flown ? entry.DepartureAirportIds : [],
        };
    }



    private static string NameOf(PreviewResort resort)
    {
        return string.IsNullOrWhiteSpace(resort.ShortName)
            ? resort.Name
            : resort.ShortName;
    }



    /// <summary>
    /// The most recent run's seconds per lookup (<see cref="RunMonitorService.HistoryOf"/>), or,
    /// before any run has one, the longest pause a worker makes between two lookups.
    /// </summary>
    private async Task<decimal> SecondsPerLookupAsync(CancellationToken cancellationToken)
    {
        var history = await _runs
            .ListHistoryAsync(new PageQuery(RunLists.Latest, RunsLookedAt, Cursor: null), cancellationToken)
            .ConfigureAwait(false);
        var recent = history
            .Items
            .Select(run => RunMonitorService.HistoryOf(run).SecondsPerLookup)
            .FirstOrDefault(perLookup => perLookup is not null);

        if (recent is { } seconds)
        {
            return seconds;
        }

        var delay = await _settings
            .GetAsync(RunSettings.PolitenessDelayMs, cancellationToken)
            .ConfigureAwait(false);
        var jitter = await _settings
            .GetAsync(RunSettings.PolitenessJitterMs, cancellationToken)
            .ConfigureAwait(false);

        return (delay + jitter) / MillisecondsPerSecond;
    }
}
