namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// One round trip of a flight set, as the store read it (<see cref="IResultStore.ReadFlightOptionsAsync"/>).
/// </summary>
/// <param name="Id">The id of the stored option.</param>
/// <param name="FareAmount">The airfare for the whole party (DESIGN §6).</param>
/// <param name="Outbound">The way out.</param>
/// <param name="Return">The way back.</param>
public sealed record StoredFlightOption
(
    Guid Id,
    decimal FareAmount,
    StoredFlightDirection Outbound,
    StoredFlightDirection Return
);
