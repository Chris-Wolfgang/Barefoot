using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// What the time zone an Admin gives an airport must look like before it is stored (DESIGN §7):
/// the IANA name of a zone the application knows.
/// </summary>
public static class AirportZone
{
    /// <summary>
    /// The time zone as it is stored: trimmed.
    /// </summary>
    /// <param name="request">The time zone as entered.</param>
    /// <exception cref="ErrorCodeException">
    /// What is wrong with it: <see cref="ReferenceErrors.TimeZoneRequired"/> or
    /// <see cref="ReferenceErrors.TimeZoneUnknown"/>.
    /// </exception>
    public static string Of(SetAirportTimeZoneRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.TimeZoneId))
        {
            throw new ErrorCodeException(ReferenceErrors.TimeZoneRequired);
        }

        var timeZoneId = request.TimeZoneId.Trim();

        if (!IsKnownZone(timeZoneId))
        {
            throw new ErrorCodeException(ReferenceErrors.TimeZoneUnknown, timeZoneId);
        }

        return timeZoneId;
    }



    /// <summary>
    /// Whether the text is the IANA id of a time zone this machine knows. A Windows id such as
    /// "Eastern Standard Time" is not one, even where the machine would resolve it. Every IANA id
    /// is far shorter than the 64 characters that are stored.
    /// </summary>
    private static bool IsKnownZone(string id)
    {
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            && zone.HasIanaId;
    }
}
