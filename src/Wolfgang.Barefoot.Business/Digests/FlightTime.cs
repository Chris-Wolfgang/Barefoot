namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// How long one direction of a round trip takes, layovers included, and whether it passes the
/// search's limit on flight time (DESIGN §4 and §7).
/// </summary>
public static class FlightTime
{
    /// <summary>
    /// The minutes from the first departure of a direction to its last arrival.
    /// </summary>
    /// <remarks>
    /// The site gives wall-clock times. When both end airports have a time zone the difference
    /// between the zones is taken out; when either has none the times are used as the site gave
    /// them, unconverted (DESIGN §7).
    /// </remarks>
    /// <param name="legs">The flights of the direction, in the order they are flown.</param>
    /// <returns>
    /// The minutes, or <see langword="null"/> when the times do not give a trip that ends after it
    /// starts.
    /// </returns>
    /// <exception cref="ArgumentException">The direction has no flights.</exception>
    public static int? MinutesOf(IReadOnlyList<LegTimes> legs)
    {
        ArgumentNullException.ThrowIfNull(legs);

        if (legs.Count == 0)
        {
            throw new ArgumentException("A direction has at least one flight.", nameof(legs));
        }

        var first = legs[0];
        var last = legs[^1];
        var departs = first.DepartureDate.ToDateTime(first.DepartureTime);
        var arrives = last.DepartureDate
            .AddDays(last.IsOvernight ? 1 : 0)
            .ToDateTime(last.ArrivalTime);

        var elapsed = arrives - departs;

        if (ZoneOf(first.DepartureTimeZoneId) is { } from && ZoneOf(last.ArrivalTimeZoneId) is { } to)
        {
            elapsed += from.GetUtcOffset(departs) - to.GetUtcOffset(arrives);
        }

        return elapsed > TimeSpan.Zero
            ? (int)elapsed.TotalMinutes
            : null;
    }



    /// <summary>
    /// Whether a round trip passes the limit: neither its way out nor its way back takes longer.
    /// A direction whose time is not known passes.
    /// </summary>
    /// <param name="outboundMinutes">The minutes the way out takes, or <see langword="null"/> when not known.</param>
    /// <param name="returnMinutes">The minutes the way back takes, or <see langword="null"/> when not known.</param>
    /// <param name="maxFlightMinutes">
    /// The most minutes either direction may take, or <see langword="null"/> for no limit.
    /// </param>
    public static bool IsWithin(int? outboundMinutes, int? returnMinutes, int? maxFlightMinutes)
    {
        return maxFlightMinutes is not { } most
            || ((outboundMinutes ?? 0) <= most && (returnMinutes ?? 0) <= most);
    }



    /// <summary>
    /// The time zone an airport names, or <see langword="null"/> when it names none or one this
    /// machine does not know.
    /// </summary>
    private static TimeZoneInfo? ZoneOf(string? timeZoneId)
    {
        return timeZoneId is not null && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone)
            ? zone
            : null;
    }
}
