using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// A room a search found on a check-in date (<see cref="IPriceHistoryStore.ReadRoomsAsync"/>).
/// </summary>
/// <param name="RoomCategoryId">The room category.</param>
/// <param name="Name">The room's name.</param>
/// <param name="CheckIn">The check-in date it was found for.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct StoredRoom(Guid RoomCategoryId, string Name, DateOnly CheckIn);
