namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The date a digest says its run was on (DESIGN §9): the day the run started where its reader
/// lives.
/// </summary>
public static class DigestDate
{
    /// <summary>
    /// The day the run started in the reader's time zone, or the UTC day when the reader has chosen
    /// no zone or one this machine does not know.
    /// </summary>
    /// <param name="runStartedUtc">When the run started.</param>
    /// <param name="timeZoneId">The reader's IANA time zone, or <see langword="null"/> for none.</param>
    public static DateOnly Of(DateTimeOffset runStartedUtc, string? timeZoneId)
    {
        var local = timeZoneId is not null && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone)
            ? TimeZoneInfo.ConvertTime(runStartedUtc, zone)
            : runStartedUtc.ToUniversalTime();

        return DateOnly.FromDateTime(local.DateTime);
    }
}
