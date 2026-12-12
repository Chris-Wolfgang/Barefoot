namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// One direction of a stored round trip: the way out or the way back.
/// </summary>
/// <param name="Legs">The flights in the order they are flown; empty when none was stored.</param>
/// <param name="IsOvernight">Whether the site marks the direction as overnight.</param>
public sealed record StoredFlightDirection
(
    IReadOnlyList<StoredFlightLeg> Legs,
    bool IsOvernight
);
