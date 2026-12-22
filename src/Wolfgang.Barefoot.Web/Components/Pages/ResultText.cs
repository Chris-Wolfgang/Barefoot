using System.Globalization;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// The words of the Results page (DESIGN §12, Results): its address, the entries of its pickers and
/// the cells of a room option. Money is written as <see cref="SearchRowText"/> writes it, and every
/// figure is the same whatever the culture of the host.
/// </summary>
internal static class ResultText
{
    /// <summary>The orders the rows can be shown in, the default first: the ones the API offers.</summary>
    public static readonly IReadOnlyList<string> Sorts = ResultLists.RowFields;



    /// <summary>
    /// The address of the page for a search and one of its runs, from the site's root. A digest's link
    /// has the same form (DESIGN §9).
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="searchRunId">
    /// The search's part of the run, or <see langword="null"/> for the search's latest run.
    /// </param>
    public static string Address(Guid searchId, Guid? searchRunId)
    {
        var results = $"searches/{searchId:D}/results";

        return searchRunId is { } run
            ? $"{results}?run={run:D}"
            : results;
    }



    /// <summary>An entry of the search picker: its name, and its status unless it is Active.</summary>
    /// <param name="search">The search, or <see langword="null"/> when the picker has none chosen.</param>
    public static string Search(SearchResponse? search)
    {
        return search switch
        {
            null => "",
            { Status: SearchStatus.Active } => search.Definition.Name,
            _ => $"{search.Definition.Name} ({search.Status.ToString().ToLowerInvariant()})",
        };
    }



    /// <summary>
    /// An entry of the run picker: when the prices were captured and how the run went, "Tue 4 Nov 2026,
    /// 06:12 · Complete · latest".
    /// </summary>
    /// <param name="run">The run, or <see langword="null"/> when the picker has none chosen.</param>
    /// <param name="zone">The viewer's time zone.</param>
    /// <param name="isLatest">Whether it is the search's latest run.</param>
    public static string Run(ResultRunResponse? run, TimeZoneInfo zone, bool isLatest)
    {
        if (run is null)
        {
            return "";
        }

        var captured = TimeZoneInfo
            .ConvertTime(run.CapturedUtc, zone)
            .ToString("ddd d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
        var outcome = run.Outcome == RunStatus.InProgress
            ? "In progress"
            : run.Outcome.ToString();

        return isLatest
            ? $"{captured} \u00b7 {outcome} \u00b7 latest"
            : $"{captured} \u00b7 {outcome}";
    }



    /// <summary>An entry of the sort picker.</summary>
    /// <param name="sort">One of <see cref="Sorts"/>.</param>
    public static string Sort(string? sort)
    {
        return sort switch
        {
            ResultLists.RoomAmount => "Room price",
            ResultLists.CheckIn => "Check-in date",
            ResultLists.ResortName => "Resort",
            _ => "Cheapest total",
        };
    }



    /// <summary>The stay of a room option: "Tue 24 Feb 2026 · 7 nights".</summary>
    /// <param name="option">The room option.</param>
    public static string Stay(ResultRowResponse option)
    {
        var nights = option.NightCount == 1
            ? "night"
            : "nights";

        return string.Create(CultureInfo.InvariantCulture, $"{option.CheckIn:ddd d MMM yyyy} \u00b7 {option.NightCount} {nights}");
    }



    /// <summary>The level and the view of a room, "Club · Beachfront"; what was not read is left out.</summary>
    /// <param name="option">The room option.</param>
    public static string LevelAndView(ResultRowResponse option)
    {
        return string.Join(" \u00b7 ", new[] { option.Level, option.View }.Where(part => !string.IsNullOrEmpty(part)));
    }



    /// <summary>
    /// The airfare from one departure airport: the cheapest, up to the dearest when they differ, and how
    /// many round trips there are: "$612 – $1,048 · 36 options".
    /// </summary>
    /// <param name="flights">The flights from the airport.</param>
    public static string Fares(ResultFlightsResponse flights)
    {
        var fares = flights.DearestFareAmount == flights.CheapestFareAmount
            ? SearchRowText.Money(flights.CheapestFareAmount)
            : SearchRowText.Money(flights.CheapestFareAmount) + " \u2013 " + SearchRowText.Money(flights.DearestFareAmount);
        var options = flights.OptionCount == 1
            ? "option"
            : "options";

        return string.Create(CultureInfo.InvariantCulture, $"{fares} \u00b7 {flights.OptionCount} {options}");
    }



    /// <summary>
    /// The two choices of the scope switch, the default first, each with the number of rows it lists:
    /// "Matching my digest filters" and "Everything found".
    /// </summary>
    /// <param name="summary">The run's summary.</param>
    public static IReadOnlyList<(ResultScope Scope, string Text, int Count)> Scopes(ResultSummaryResponse summary)
    {
        return
        [
            (ResultScope.MatchingFilters, "Matching my digest filters", summary.MatchCount),
            (ResultScope.Everything, "Everything found", summary.FoundCount),
        ];
    }



    /// <summary>The first part of the summary: "62 of 214 room options match your digest filters".</summary>
    /// <param name="summary">The run's summary.</param>
    public static string Matches(ResultSummaryResponse summary)
    {
        var options = summary.FoundCount == 1
            ? "room option"
            : "room options";
        var verb = summary.FoundCount == 1
            ? "matches"
            : "match";

        return string.Create(CultureInfo.InvariantCulture, $"{summary.MatchCount} of {summary.FoundCount} {options} {verb} your digest filters");
    }



    /// <summary>Where the cheapest total is: "(Grande St. Lucian, Wed 24 Feb 2027, from PHL)", or "room only".</summary>
    /// <param name="cheapest">The cheapest total.</param>
    public static string Where(CheapestTotalResponse cheapest)
    {
        var from = cheapest.AirportCode is { } airport
            ? "from " + airport
            : "room only";

        return string.Create(CultureInfo.InvariantCulture, $"({cheapest.ResortName}, {cheapest.CheckIn:ddd d MMM yyyy}, {from})");
    }



    /// <summary>
    /// The change of the cheapest total since the run before, in words as well as by its arrow, so it is
    /// not told by colour alone: "▼ $486 cheaper vs Sat 1 Nov 2026". It is <see langword="null"/> when there
    /// is nothing to compare with.
    /// </summary>
    /// <param name="summary">The run's summary.</param>
    /// <param name="zone">The viewer's time zone.</param>
    public static string? Change(ResultSummaryResponse summary, TimeZoneInfo zone)
    {
        if (summary is not { ChangeAmount: { } change, PreviousCapturedUtc: { } previous })
        {
            return null;
        }

        var when = TimeZoneInfo
            .ConvertTime(previous, zone)
            .ToString("ddd d MMM yyyy", CultureInfo.InvariantCulture);

        return change switch
        {
            < 0 => $"\u25bc {SearchRowText.Money(-change)} cheaper vs {when}",
            > 0 => $"\u25b2 {SearchRowText.Money(change)} dearer vs {when}",
            _ => $"unchanged vs {when}",
        };
    }



    /// <summary>The warning about offline resorts: "1 resort offline — Halcyon Beach was not looked up".</summary>
    /// <param name="resorts">The offline resorts, at least one.</param>
    public static string Offline(IReadOnlyList<string> resorts)
    {
        var (count, verb) = resorts.Count == 1
            ? ("1 resort", "was")
            : (string.Create(CultureInfo.InvariantCulture, $"{resorts.Count} resorts"), "were");

        return $"{count} offline \u2014 {string.Join(", ", resorts)} {verb} not looked up";
    }



    /// <summary>What the page says when the run found rooms but none pass the digest filters.</summary>
    /// <param name="summary">The run's summary.</param>
    public static string NoMatches(ResultSummaryResponse summary)
    {
        var options = summary.FoundCount == 1
            ? "room option"
            : "room options";

        return string.Create(CultureInfo.InvariantCulture, $"None of the {summary.FoundCount} {options} this run found match your digest filters.");
    }
}
