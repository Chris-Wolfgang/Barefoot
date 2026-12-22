namespace Wolfgang.Barefoot.Web.Presentation;

/// <summary>
/// The digest filters in the units the editor asks for them in: the price in whole dollars and the flight
/// time in whole hours, as the mockup has them. The search holds an amount and minutes.
/// </summary>
/// <remarks>
/// A stored value that is not whole (an amount with cents, a flight time that is not whole hours) is shown
/// rounded up, and is kept as it is until the person enters another.
/// </remarks>
internal static class FilterUnits
{
    private const int MinutesPerHour = 60;



    /// <summary>The amount in whole dollars, rounded up.</summary>
    /// <param name="amount">The amount, or <see langword="null"/> for none.</param>
    public static int? DollarsOf(decimal? amount)
    {
        return amount is { } value
            ? (int)Math.Min(decimal.Ceiling(value), int.MaxValue)
            : null;
    }



    /// <summary>The minutes in whole hours, rounded up.</summary>
    /// <param name="minutes">The minutes, or <see langword="null"/> for none.</param>
    public static int? HoursOf(int? minutes)
    {
        return minutes is { } value
            ? (int)Math.Ceiling(value / (double)MinutesPerHour)
            : null;
    }



    /// <summary>The hours in minutes, no more than an <see cref="int"/> holds.</summary>
    /// <param name="hours">The hours, or <see langword="null"/> for none.</param>
    public static int? MinutesOf(int? hours)
    {
        return hours is { } value
            ? (int)Math.Clamp(value * (long)MinutesPerHour, int.MinValue, int.MaxValue)
            : null;
    }
}
