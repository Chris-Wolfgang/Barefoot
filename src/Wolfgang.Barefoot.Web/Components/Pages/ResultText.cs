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
}
