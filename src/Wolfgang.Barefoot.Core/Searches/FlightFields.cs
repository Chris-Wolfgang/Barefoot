using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The values of a search that matter only for flights (Barefoot#67): the cabin, the departure
/// airports, the longest flight and the most stops. Without flights they are neither stored nor
/// given back.
/// </summary>
public static class FlightFields
{
    /// <summary>
    /// The definition as it is stored: unchanged when it includes flights, and otherwise without a
    /// cabin, departure airports, a longest flight or a most stops.
    /// </summary>
    /// <param name="definition">The definition as entered.</param>
    /// <exception cref="ArgumentNullException"><paramref name="definition"/> is <see langword="null"/>.</exception>
    public static SearchDefinition DropUnused(SearchDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        return definition.IncludeFlights
            ? definition
            : definition with
            {
                Cabin = null,
                DepartureAirportIds = [],
                MaxFlightMinutes = null,
                MaxStopCount = null,
            };
    }
}
