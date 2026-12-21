using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// The words a row of the searches list shows (DESIGN §12, Searches list): the check-in window, the
/// last run, the cheapest total and its change, and the "Showing 26–50 of 62" line under the list
/// (ADR 0012 §5). Every figure is formatted the same whatever the culture of the host.
/// </summary>
internal static class SearchRowText
{
    /// <summary>What a cell shows when there is nothing to show.</summary>
    public const string None = "\u2014";



    /// <summary>
    /// The check-in window: month and day for one that repeats every year, the dates for one that
    /// does not.
    /// </summary>
    /// <param name="definition">The search's definition.</param>
    public static string Window(SearchDefinition definition)
    {
        return definition.WindowKind switch
        {
            WindowKind.Recurring => MonthDay(definition.RecurringFirstMonth, definition.RecurringFirstDay)
                + " \u2013 "
                + MonthDay(definition.RecurringLastMonth, definition.RecurringLastDay)
                + ", every year",
            WindowKind.OneTime => Date(definition.FirstCheckIn) + " \u2013 " + Date(definition.LastCheckIn),
            _ => None,
        };
    }



    /// <summary>The date of the last run and how the search fared on it, or <see cref="None"/> when it never ran.</summary>
    /// <param name="lastRun">The last run, or <see langword="null"/>.</param>
    public static string LastRun(SearchLastRunResponse? lastRun)
    {
        return lastRun is null
            ? None
            : lastRun.StartedUtc.ToString("d MMM yyyy", CultureInfo.InvariantCulture) + " \u00b7 " + Outcome(lastRun.Status);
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
