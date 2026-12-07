using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// What identifies a room across the runs of a search: the resort, the room category and the
/// check-in date (DESIGN §7).
/// </summary>
/// <param name="ResortId">The resort.</param>
/// <param name="RoomCategoryCode">The room category code, compared exactly as the site writes it.</param>
/// <param name="CheckIn">The check-in date.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RoomKey(Guid ResortId, string RoomCategoryCode, DateOnly CheckIn);
