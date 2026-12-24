using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// The words a row of the searches list shows (DESIGN §12, Searches list): the stay, the check-in
/// window, the last run, the cheapest total and its change, and the "Showing 26–50 of 62" line under
/// the list (ADR 0012 §5). Every figure is formatted the same whatever the culture of the host.
/// </summary>
internal static class SearchRowText
{
    /// <summary>What a cell shows when there is nothing to show.</summary>
    public const string None = "\u2014";

    /// <summary>What stands between two facts on one line.</summary>
    public const string Separator = " \u00b7 ";



    /// <summary>Where the search is edited (<see cref="SearchEditor"/>).</summary>
    /// <param name="search">The search.</param>
    public static string AddressOf(SearchResponse search)
    {
        return "/searches/" + search.Id.ToString();
    }



    /// <summary>
    /// What a search asks for in a few words, as its generated subtitle says it: "7 nights · 2 adults ·
    /// 1 child · flights".
    /// </summary>
    /// <param name="definition">The search's definition.</param>
    public static string Stay(SearchDefinition definition)
    {
        List<string> parts =
        [
            Count(definition.NightCount, "night", "nights"),
            Count(definition.AdultCount, "adult", "adults"),
        ];

        if (definition.ChildCount > 0)
        {
            parts.Add(Count(definition.ChildCount, "child", "children"));
        }

        if (definition.InfantCount > 0)
        {
            parts.Add(Count(definition.InfantCount, "infant", "infants"));
        }

        if (definition.IncludeFlights)
        {
            parts.Add("flights");
        }

        return string.Join(Separator, parts);
    }



    /// <summary>
    /// The check-in window on one line: month and day for one that repeats every year, the dates for
    /// one that does not.
    /// </summary>
    /// <param name="definition">The search's definition.</param>
    public static string Window(SearchDefinition definition)
    {
        if (WindowEnds(definition) is not var (first, last))
        {
            return None;
        }

        return definition.WindowKind == WindowKind.Recurring
            ? first + " \u2013 " + last + ", every year"
            : first + " \u2013 " + last;
    }



    /// <summary>
    /// The first and the last check-in of the window, which a row shows on a line each, or
    /// <see langword="null"/> when the search has no window.
    /// </summary>
    /// <param name="definition">The search's definition.</param>
    public static (string First, string Last)? WindowEnds(SearchDefinition definition)
    {
        return definition.WindowKind switch
        {
            WindowKind.Recurring =>
            (
                MonthDay(definition.RecurringFirstMonth, definition.RecurringFirstDay),
                MonthDay(definition.RecurringLastMonth, definition.RecurringLastDay)
            ),
            WindowKind.OneTime => (Date(definition.FirstCheckIn), Date(definition.LastCheckIn)),
            _ => null,
        };
    }



    /// <summary>
    /// Whether a one-time window is over: its last check-in is before today. Today is the UTC date, as
    /// it is where a run decides the same (<c>RunStarter</c>), so the list and the runs change on the
    /// same day. A recurring window never passes.
    /// </summary>
    /// <param name="definition">The search's definition.</param>
    /// <param name="now">The time now.</param>
    public static bool HasPassed(SearchDefinition definition, DateTimeOffset now)
    {
        return definition.WindowKind == WindowKind.OneTime
            && definition.LastCheckIn < DateOnly.FromDateTime(now.UtcDateTime);
    }



    /// <summary>The date of the last run and how the search fared on it, or <see cref="None"/> when it never ran.</summary>
    /// <param name="lastRun">The last run, or <see langword="null"/>.</param>
    public static string LastRun(SearchLastRunResponse? lastRun)
    {
        return lastRun is null
            ? None
            : RunDate(lastRun) + Separator + Outcome(lastRun.Status);
    }



    /// <summary>The date a run started, in UTC.</summary>
    /// <param name="lastRun">The run.</param>
    public static string RunDate(SearchLastRunResponse lastRun)
    {
        return lastRun.StartedUtc.ToString("d MMM yyyy", CultureInfo.InvariantCulture);
    }



    /// <summary>The class that colours an outcome. The words say the same (ADR 0008 §13).</summary>
    /// <param name="status">The outcome.</param>
    public static string OutcomeClass(RecentResultStatus status)
    {
        return status switch
        {
            RecentResultStatus.Complete => "searches-ok",
            RecentResultStatus.Incomplete => "searches-warning",
            RecentResultStatus.Failed => "searches-bad",
            _ => "searches-neutral",
        };
    }



    /// <summary>The class that colours a status. The words say the same (ADR 0008 §13).</summary>
    /// <param name="status">The status.</param>
    public static string StatusClass(SearchStatus status)
    {
        return status == SearchStatus.Active
            ? "searches-ok"
            : "searches-neutral";
    }



    /// <summary>The class that colours a change: cheaper, dearer, or neither.</summary>
    /// <param name="amount">The change, or <see langword="null"/>.</param>
    public static string ChangeClass(decimal? amount)
    {
        return amount switch
        {
            < 0 => "searches-cheaper",
            > 0 => "searches-dearer",
            _ => "searches-unchanged",
        };
    }



    /// <summary>An outcome in the UI's words (ADR 0008 §4).</summary>
    /// <param name="status">The outcome.</param>
    public static string Outcome(RecentResultStatus status)
    {
        return status == RecentResultStatus.InProgress
            ? "In progress"
            : status.ToString();
    }



    /// <summary>A total in whole dollars, or <see cref="None"/>.</summary>
    /// <param name="amount">The amount, or <see langword="null"/>.</param>
    public static string Money(decimal? amount)
    {
        if (amount is not { } value)
        {
            return None;
        }

        var sign = value < 0
            ? "-$"
            : "$";

        return sign + Math.Abs(value).ToString("N0", CultureInfo.InvariantCulture);
    }



    /// <summary>The change since the run before, signed, or <see cref="None"/>: negative is cheaper.</summary>
    /// <param name="amount">The change, or <see langword="null"/>.</param>
    public static string Change(decimal? amount)
    {
        return amount > 0
            ? "+" + Money(amount)
            : Money(amount);
    }



    /// <summary>The line under a page of rows: "Showing 26–50 of 62".</summary>
    /// <param name="page">The page shown.</param>
    /// <typeparam name="T">The row type.</typeparam>
    public static string Showing<T>(Page<T> page)
    {
        var first = page.FirstItemIndex + 1;
        var last = page.FirstItemIndex + page.Items.Count;

        return string.Create(CultureInfo.InvariantCulture, $"Showing {first}\u2013{last} of {page.TotalCount}");
    }



    private static string Count(int count, string one, string many)
    {
        return count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
    }



    private static string MonthDay(int? month, int? day)
    {
        return month is { } m && day is { } d
            ? CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(m) + " " + d.ToString(CultureInfo.InvariantCulture)
            : "?";
    }



    private static string Date(DateOnly? date)
    {
        return date?.ToString("d MMM yyyy", CultureInfo.InvariantCulture) ?? "?";
    }
}
