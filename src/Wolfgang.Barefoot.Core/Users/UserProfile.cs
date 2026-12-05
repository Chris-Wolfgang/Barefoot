namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// The preferences a person sets for themselves (ADR 0004 §8), already checked.
/// </summary>
/// <param name="TimeZoneId">
/// The IANA time zone they read times in, or <see langword="null"/> to use the zone of the device
/// they are on.
/// </param>
/// <param name="DefaultAdultCount">How many adults a new search of theirs starts with.</param>
/// <param name="DefaultChildCount">How many children a new search of theirs starts with.</param>
/// <param name="DefaultInfantCount">How many infants a new search of theirs starts with.</param>
public sealed record UserProfile
(
    string? TimeZoneId,
    int DefaultAdultCount,
    int DefaultChildCount,
    int DefaultInfantCount
);
