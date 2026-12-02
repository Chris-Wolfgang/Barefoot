using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// The error codes of the people who have signed in (ADR 0004 §8).
/// </summary>
public static class UserErrors
{
    private const int Refused = 422;



    /// <summary>Nobody with that id has signed in. Its argument is the id.</summary>
    public static readonly ErrorCode NotFound =
        new("user.not_found", 404, "There is no person {0}.");



    /// <summary>
    /// The terms a person accepted are not the version in force (ADR 0008 §6). Its arguments are
    /// the version given and the version in force.
    /// </summary>
    public static readonly ErrorCode TermsVersionNotCurrent = new
    (
        "user.terms_version_not_current",
        Refused,
        "Version {0} of the terms is not the one in force. Reload the page and read version {1}.",
        ErrorSeverity.Warning
    );



    /// <summary>The time zone is not an IANA zone the application knows. Its argument is what was given.</summary>
    public static readonly ErrorCode TimeZoneUnknown =
        new("user.time_zone_unknown", Refused, "'{0}' is not a time zone the application knows.", ErrorSeverity.Warning);



    /// <summary>The party a new search starts with has no adult.</summary>
    public static readonly ErrorCode AdultsNotPositive =
        new("user.adults_not_positive", Refused, "A party has at least 1 adult.", ErrorSeverity.Warning);



    /// <summary>The party a new search starts with has fewer than no children or infants.</summary>
    public static readonly ErrorCode YoungTravellersNegative =
        new("user.young_travellers_negative", Refused, "The number of children and of infants cannot be below 0.", ErrorSeverity.Warning);
}
