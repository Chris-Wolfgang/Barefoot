using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// What one run's lookup read for a room (<see cref="IPriceHistoryStore.ReadPricesAsync"/>).
/// </summary>
/// <param name="CapturedUtc">
/// When the lookup ended, or when its run started for a lookup that recorded no instant.
/// </param>
/// <param name="RoomAmount">
/// The cheapest price of the room for the whole stay, or <see langword="null"/> when the lookup
/// failed or the room was not offered.
/// </param>
/// <param name="CheapestFareAmount">
/// The cheapest airfare from the departure airport asked for, or <see langword="null"/> when none
/// was asked for or none was found.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StoredPrice(DateTimeOffset CapturedUtc, decimal? RoomAmount, decimal? CheapestFareAmount);
