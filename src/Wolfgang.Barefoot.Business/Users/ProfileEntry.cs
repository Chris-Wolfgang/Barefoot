using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Users;

/// <summary>
/// What a person's own preferences must look like before they are stored (ADR 0004 §8): a time
/// zone the application knows, or none, and a party of at least one adult.
/// </summary>
public static class ProfileEntry
{
    /// <summary>The most characters of a time zone's id: the length of the column.</summary>
    public const int MaxTimeZoneIdLength = 64;



    /// <summary>
    /// The preferences as they are stored: the time zone trimmed, and no time zone when none or
    /// only spaces were given.
    /// </summary>
    /// <param name="request">The preferences as entered.</param>
    /// <exception cref="ErrorCodeException">
    /// The first thing wrong with them: <see cref="UserErrors.TimeZoneUnknown"/>,
    /// <see cref="UserErrors.AdultsNotPositive"/> or <see cref="UserErrors.YoungTravellersNegative"/>.
    /// </exception>
    public static UserProfile Of(UpdateProfileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var timeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId)
            ? null
            : request.TimeZoneId.Trim();

        if (timeZoneId is not null && !IsKnownZone(timeZoneId))
        {
            throw new ErrorCodeException(UserErrors.TimeZoneUnknown, timeZoneId);
        }

        if (request.DefaultAdultCount < 1)
        {
            throw new ErrorCodeException(UserErrors.AdultsNotPositive);
        }

        if (request.DefaultChildCount < 0 || request.DefaultInfantCount < 0)
        {
            throw new ErrorCodeException(UserErrors.YoungTravellersNegative);
        }

        return new UserProfile
        (
            timeZoneId,
            request.DefaultAdultCount,
            request.DefaultChildCount,
            request.DefaultInfantCount
        );
    }



    /// <summary>
    /// Whether the text is the IANA id of a time zone this machine knows and short enough to
    /// store. A Windows id such as "Eastern Standard Time" is not one, even where the machine
    /// would resolve it.
    /// </summary>
    private static bool IsKnownZone(string id)
    {
        return id.Length <= MaxTimeZoneIdLength
            && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone)
            && zone.HasIanaId;
    }
}
