using System.Globalization;

namespace Wolfgang.Barefoot.Core.SystemStatus;

/// <summary>
/// The monthly free database allowance (ADR 0001 §3): when it comes back once it is used up, and the
/// sentence every headless tool prints when it meets a used-up one.
/// </summary>
public static class FreeAllowance
{
    /// <summary>
    /// When the allowance is given again: 00:00 UTC on the first day of the month after
    /// <paramref name="now"/>.
    /// </summary>
    /// <param name="now">The present instant, in any offset.</param>
    public static DateTimeOffset ResetsAtUtc(DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();

        return new DateTimeOffset(utc.Year, utc.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(1);
    }



    /// <summary>
    /// The sentence for a used-up allowance: when the database comes back, in UTC and in
    /// <paramref name="localTimeZone"/>.
    /// </summary>
    /// <param name="resetsAtUtc">The instant the allowance comes back, in any offset.</param>
    /// <param name="localTimeZone">The time zone of the machine the sentence is shown on.</param>
    /// <example>
    /// <code>
    /// // "Monthly free database allowance used up. The database is paused until
    /// //  1 December 2026 00:00 UTC (7:00 PM 30 November, local time)."
    /// var sentence = FreeAllowance.UsedUp(resetsAtUtc, TimeZoneInfo.Local);
    /// </code>
    /// </example>
    public static string UsedUp(DateTimeOffset resetsAtUtc, TimeZoneInfo localTimeZone)
    {
        ArgumentNullException.ThrowIfNull(localTimeZone);

        var utc = resetsAtUtc.ToUniversalTime();
        var local = TimeZoneInfo.ConvertTime(utc, localTimeZone);

        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"Monthly free database allowance used up. The database is paused until {utc:d MMMM yyyy HH:mm} UTC ({local:h:mm tt d MMMM}, local time)."
        );
    }
}
