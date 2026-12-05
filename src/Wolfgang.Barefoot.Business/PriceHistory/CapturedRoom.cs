using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// One room on one check-in date that a run captured a price for (<see cref="PriceHistoryOptions"/>).
/// </summary>
/// <param name="RoomCategoryId">The room category.</param>
/// <param name="Name">The room name.</param>
/// <param name="CheckIn">The check-in date.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct CapturedRoom(Guid RoomCategoryId, string Name, DateOnly CheckIn);
