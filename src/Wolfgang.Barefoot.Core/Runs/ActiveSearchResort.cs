using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// One resort of an <see cref="ActiveSearch"/>, as the catalog knows it when the run starts.
/// </summary>
/// <param name="ResortId">The resort.</param>
/// <param name="GatewayAirportId">
/// The airport the resort is flown into, or <see langword="null"/> when the catalog names none.
/// </param>
/// <param name="IsOnline">Whether the booking site lists the resort on the day.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ActiveSearchResort(Guid ResortId, Guid? GatewayAirportId, bool IsOnline);
