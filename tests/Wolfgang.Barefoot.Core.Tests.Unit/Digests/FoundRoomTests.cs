using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Digests;

/// <summary>
/// A found room that was not given its category code has an empty one, never <see langword="null"/>.
/// </summary>
public sealed class FoundRoomTests
{
    [Fact]
    public void RoomCategoryCode_when_not_set_is_empty()
    {
        var room = new FoundRoom
        {
            SearchItemId = Guid.Parse("11111111-2222-4333-8444-555555555555"),
            ResortId = Guid.Parse("66666666-7777-4888-9999-aaaaaaaaaaaa"),
            CheckIn = new DateOnly(2026, 8, 9),
            CheckOut = new DateOnly(2026, 8, 16),
            RoomCategoryId = Guid.Parse("bbbbbbbb-cccc-4ddd-8eee-ffffffffffff"),
            RoomName = "Grande Rondoval Butler Suite",
        };

        Assert.Equal(string.Empty, room.RoomCategoryCode);
    }
}
