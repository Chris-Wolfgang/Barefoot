using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.Tests.Unit.PriceHistory;

/// <summary>
/// The pickers offer each captured room once, by name, and each captured check-in date once,
/// earliest first (DESIGN §12, Price history).
/// </summary>
public sealed class PriceHistoryOptionsTests
{
    private static readonly Guid RoomA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly Guid RoomB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static readonly DateOnly Feb24 = new(2027, 2, 24);

    private static readonly DateOnly Mar3 = new(2027, 3, 3);



    [Fact]
    public void Of_when_a_room_was_captured_more_than_once_lists_it_once_by_name()
    {
        var options = PriceHistoryOptions.Of
        (
            [new(RoomA, "Oceanview", Feb24), new(RoomB, "Beachfront", Feb24), new(RoomA, "Oceanview", Mar3)]
        );

        Assert.Equal
        (
            [new PriceHistoryRoomOption(RoomB, "Beachfront"), new PriceHistoryRoomOption(RoomA, "Oceanview")],
            options.Rooms
        );
    }



    [Fact]
    public void Of_when_two_rooms_share_a_name_lists_both_by_id()
    {
        var options = PriceHistoryOptions.Of([new(RoomB, "Oceanview", Feb24), new(RoomA, "Oceanview", Feb24)]);

        Assert.Equal([RoomA, RoomB], options.Rooms.Select(room => room.RoomCategoryId));
    }



    [Theory]
    [InlineData("Oceanview", "Ocean view")]
    [InlineData("Ocean view", "Oceanview")]
    public void Of_when_a_room_was_captured_under_two_names_lists_it_under_the_one_that_comes_first(string first, string second)
    {
        var options = PriceHistoryOptions.Of([new(RoomA, first, Feb24), new(RoomA, second, Mar3)]);

        Assert.Equal(new PriceHistoryRoomOption(RoomA, "Ocean view"), Assert.Single(options.Rooms));
    }



    [Fact]
    public void Of_when_given_captures_lists_each_check_in_date_once_earliest_first()
    {
        var options = PriceHistoryOptions.Of
        (
            [new(RoomA, "Oceanview", Mar3), new(RoomB, "Beachfront", Feb24), new(RoomB, "Beachfront", Mar3)]
        );

        Assert.Equal([Feb24, Mar3], options.CheckIns);
    }



    [Fact]
    public void Of_when_nothing_was_captured_offers_nothing()
    {
        var options = PriceHistoryOptions.Of([]);

        Assert.Empty(options.Rooms);
        Assert.Empty(options.CheckIns);
    }



    [Fact]
    public void Of_when_the_captured_rooms_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("captured", () => PriceHistoryOptions.Of(null!));
    }
}
