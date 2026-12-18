using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// What a search preview needs to know of one resort (Barefoot#69): its names, its gateway airport
/// and whether the booking site lists it now.
/// </summary>
/// <param name="ResortId">The resort.</param>
/// <param name="Name">The site's name for it.</param>
/// <param name="ShortName">The short name an Admin gave it, or <see langword="null"/> for none.</param>
/// <param name="GatewayAirportId">The airport its flights land at, or <see langword="null"/> for none.</param>
/// <param name="IsOnline">Whether the booking site lists it now, so a run looks it up.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PreviewResort
(
    Guid ResortId,
    string Name,
    string? ShortName,
    Guid? GatewayAirportId,
    bool IsOnline
);
