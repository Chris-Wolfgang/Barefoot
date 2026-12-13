using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// The error codes of the Results screen (DESIGN §12, Results).
/// </summary>
public static class ResultErrors
{
    /// <summary>
    /// There is no flight set with the id that was given, or no search that wanted it is seen. Its
    /// argument is the flight set's id.
    /// </summary>
    public static readonly ErrorCode FlightSetNotFound =
        new("result.flight_set_not_found", 404, "There is no flight set {0}.");
}
