using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// One flight of a stored round trip: who flies it, in which cabin, and when and where it leaves
/// and lands.
/// </summary>
/// <param name="Times">
/// When and where the flight leaves and lands, in wall-clock times, with each airport's time zone
/// when the catalog has one (DESIGN §7).
/// </param>
/// <param name="Carrier">The airline that sells the flight.</param>
/// <param name="FlightNumber">The flight number.</param>
/// <param name="OperatingCarrier">The airline that flies it.</param>
/// <param name="CabinName">The cabin as the airline names it.</param>
public sealed record StoredFlightLeg
(
    FoundLeg Times,
    string Carrier,
    string FlightNumber,
    string OperatingCarrier,
    string CabinName
);
