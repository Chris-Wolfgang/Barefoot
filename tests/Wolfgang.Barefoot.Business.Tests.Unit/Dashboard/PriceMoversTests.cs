using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Contracts.Dashboard;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Dashboard;

/// <summary>
/// The Biggest movers list holds the rooms whose price moved most, drop or rise, between the
/// caller's last two runs (DESIGN §12).
/// </summary>
public sealed class PriceMoversTests
{
    private static readonly DateOnly Feb24 = new(2027, 2, 24);



    [Fact]
    public void Biggest_when_rooms_moved_lists_the_largest_change_first_whether_a_drop_or_a_rise()
    {
        var movers = PriceMovers.Biggest([Mover("A", 100m), Mover("B", -300m), Mover("C", 200m)], count: 3);

        Assert.Equal(["B", "C", "A"], movers.Select(mover => mover.ResortName));
    }



    [Fact]
    public void Biggest_when_more_rooms_moved_than_the_count_lists_the_count()
    {
        var movers = PriceMovers.Biggest([Mover("A", 100m), Mover("B", -300m), Mover("C", 200m)], count: 2);

        Assert.Equal(["B", "C"], movers.Select(mover => mover.ResortName));
    }



    [Fact]
    public void Biggest_when_a_price_did_not_change_leaves_the_room_out()
    {
        var movers = PriceMovers.Biggest([Mover("A", 0m), Mover("B", -0.01m)], count: 5);

        Assert.Equal("B", Assert.Single(movers).ResortName);
    }



    [Fact]
    public void Biggest_when_two_rooms_moved_by_the_same_amount_lists_the_drop_before_the_rise()
    {
        var movers = PriceMovers.Biggest([Mover("A", 150m), Mover("B", -150m)], count: 5);

        Assert.Equal([-150m, 150m], movers.Select(mover => mover.ChangeAmount));
    }



    [Fact]
    public void Biggest_when_the_changes_are_the_same_lists_by_resort_then_check_in_then_room()
    {
        var movers = PriceMovers.Biggest
        (
            [
                Mover("B", -150m),
                Mover("A", -150m, checkIn: new DateOnly(2027, 3, 3)),
                Mover("A", -150m),
                Mover("A", -150m, "Beachfront"),
            ],
            count: 5
        );

        Assert.Equal
        (
            [("A", Feb24, "Beachfront"), ("A", Feb24, "Oceanview"), ("A", new DateOnly(2027, 3, 3), "Oceanview"), ("B", Feb24, "Oceanview")],
            movers.Select(mover => (mover.ResortName, mover.CheckIn, mover.RoomName))
        );
    }



    [Fact]
    public void Biggest_when_the_count_is_zero_or_nothing_moved_is_empty()
    {
        Assert.Empty(PriceMovers.Biggest([Mover("A", 100m)], count: 0));
        Assert.Empty(PriceMovers.Biggest([], count: 5));
    }



    [Fact]
    public void Biggest_when_the_count_is_negative_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>("count", () => PriceMovers.Biggest([], count: -1));
    }



    [Fact]
    public void Biggest_when_the_changes_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("changes", () => PriceMovers.Biggest(null!, count: 5));
    }



    private static PriceMoverResponse Mover(string resortName, decimal change, string roomName = "Oceanview", DateOnly? checkIn = null)
    {
        return new PriceMoverResponse(Guid.NewGuid(), resortName, roomName, checkIn ?? Feb24, NightCount: 7, change);
    }
}
