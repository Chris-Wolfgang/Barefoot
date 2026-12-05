using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// What the two values an Admin gives a resort must look like before they are stored (DESIGN §7):
/// a short name within the length that is stored, and a drive time that is not negative.
/// </summary>
public static class ResortEntry
{
    /// <summary>The most characters of a short name: the length of the column.</summary>
    public const int MaxShortNameLength = 200;



    /// <summary>
    /// The values as they are stored: the short name trimmed.
    /// </summary>
    /// <param name="request">The short name and the drive time as entered.</param>
    /// <exception cref="ErrorCodeException">
    /// The first thing wrong with them: <see cref="ReferenceErrors.ShortNameRequired"/>,
    /// <see cref="ReferenceErrors.ShortNameTooLong"/> or <see cref="ReferenceErrors.DriveMinutesNegative"/>.
    /// </exception>
    public static ResortEdit Of(UpdateResortRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.ShortName))
        {
            throw new ErrorCodeException(ReferenceErrors.ShortNameRequired);
        }

        var shortName = request.ShortName.Trim();

        if (shortName.Length > MaxShortNameLength)
        {
            throw new ErrorCodeException(ReferenceErrors.ShortNameTooLong, MaxShortNameLength);
        }

        if (request.DriveMinutes < 0)
        {
            throw new ErrorCodeException(ReferenceErrors.DriveMinutesNegative);
        }

        return new ResortEdit(shortName, request.DriveMinutes);
    }
}
