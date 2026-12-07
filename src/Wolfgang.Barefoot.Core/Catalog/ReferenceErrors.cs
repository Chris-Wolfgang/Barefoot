using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The error codes of the reference data an Admin edits (DESIGN §7).
/// </summary>
public static class ReferenceErrors
{
    private const int Refused = 422;



    /// <summary>The resort's short name is empty.</summary>
    public static readonly ErrorCode ShortNameRequired =
        new("resort.short_name_required", Refused, "Give the resort a short name.", ErrorSeverity.Warning);

    /// <summary>The short name is longer than is stored. Its argument is the most characters.</summary>
    public static readonly ErrorCode ShortNameTooLong =
        new("resort.short_name_too_long", Refused, "A short name is at most {0} characters.", ErrorSeverity.Warning);

    /// <summary>The drive time is less than zero.</summary>
    public static readonly ErrorCode DriveMinutesNegative =
        new("resort.drive_minutes_negative", Refused, "The drive time cannot be less than zero minutes.", ErrorSeverity.Warning);
}
