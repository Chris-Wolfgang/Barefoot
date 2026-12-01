namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// One round trip a flight lookup found, as the digest looks at it (<see cref="CheapestFares"/>).
/// </summary>
/// <param name="AirportCode">The code of the airport the trip starts from.</param>
/// <param name="FareAmount">The airfare for all travellers.</param>
/// <param name="OutboundStopCount">How many stops the way out has: its legs less one.</param>
/// <param name="ReturnStopCount">How many stops the way back has: its legs less one.</param>
public sealed record FareOption
(
    string AirportCode,
    decimal FareAmount,
    int OutboundStopCount,
    int ReturnStopCount
);
