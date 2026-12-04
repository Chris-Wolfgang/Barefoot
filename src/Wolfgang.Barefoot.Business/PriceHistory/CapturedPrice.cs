using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// What one run read for a room on a check-in date, before it is a point of the price history
/// (<see cref="PriceCaptures"/>).
/// </summary>
/// <param name="CapturedUtc">When the price was read.</param>
/// <param name="RoomAmount">
/// The price of the room for the whole stay, or <see langword="null"/> when the lookup failed or the
/// room was not offered.
/// </param>
/// <param name="CheapestFareAmount">
/// The cheapest airfare from the departure airport asked for, or <see langword="null"/> when none
/// was asked for or none was found.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CapturedPrice(DateTimeOffset CapturedUtc, decimal? RoomAmount, decimal? CheapestFareAmount);
