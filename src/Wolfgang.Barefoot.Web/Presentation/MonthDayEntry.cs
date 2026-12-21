namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// One end of a recurring check-in window as it is being entered: a month and a day, either of which may
/// not be chosen yet.
/// </summary>
/// <param name="month">The month, or <see langword="null"/>.</param>
/// <param name="day">The day of the month, or <see langword="null"/>.</param>
internal sealed class MonthDayEntry(int? month, int? day)
{
    private const int LongestMonth = 31;

    /// <summary>A leap year: 29 February is a day a recurring window may name.</summary>
    private const int LeapYear = 2024;



    /// <summary>The month, 1 to 12, or <see langword="null"/> while none is chosen.</summary>
    public int? Month { get; private set; } = month;



    /// <summary>The day of the month, or <see langword="null"/> while none is chosen.</summary>
    public int? Day { get; set; } = day;



    /// <summary>The days the month can have; every day a month can have while none is chosen.</summary>
    public IReadOnlyList<int> Days => Enumerable
        .Range(1, LastDay)
        .ToList();



    private int LastDay => Month is { } month
        ? DateTime.DaysInMonth(LeapYear, month)
        : LongestMonth;



    /// <summary>
    /// Chooses the month. A day the month does not have becomes its last one.
    /// </summary>
    /// <param name="chosen">The month, 1 to 12, or <see langword="null"/>.</param>
    public void ChooseMonth(int? chosen)
    {
        Month = chosen;
        Day = Day is { } day
            ? Math.Min(day, LastDay)
            : null;
    }
}
