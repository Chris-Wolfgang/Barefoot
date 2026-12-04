using Wolfgang.Barefoot.Business.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// A row's change is measured against the previous run's total for the same resort, room and
/// check-in (DESIGN §12, Results).
/// </summary>
public sealed class PreviousTotalsTests
{
    private static readonly Guid Resort = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid OtherResort = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly DateOnly CheckIn = new(2027, 2, 24);



    [Fact]
    public void RoomKey_when_made_holds_the_resort_the_room_and_the_check_in()
    {
        var room = new RoomKey(Resort, "OV", CheckIn);

        Assert.Equal(Resort, room.ResortId);
        Assert.Equal("OV", room.RoomCategoryCode);
        Assert.Equal(CheckIn, room.CheckIn);
    }



    [Fact]
    public void ChangeOf_when_there_is_no_previous_run_is_none()
    {
        var change = PreviousTotals.NoPreviousRun.ChangeOf(new RoomKey(Resort, "OV", CheckIn), 4100m);

        Assert.Equal(ResultChange.None, change);
    }



    [Fact]
    public void ChangeOf_when_the_previous_run_had_the_room_is_the_difference()
    {
        var previous = PreviousTotals.Of([new(new RoomKey(Resort, "OV", CheckIn), 4300m)]);

        var change = previous.ChangeOf(new RoomKey(Resort, "OV", CheckIn), 4100m);

        Assert.Equal(new ResultChange(-200m, IsNew: false), change);
    }



    [Fact]
    public void ChangeOf_when_the_previous_run_was_empty_is_new()
    {
        var change = PreviousTotals.Of([]).ChangeOf(new RoomKey(Resort, "OV", CheckIn), 4100m);

        Assert.Equal(new ResultChange(Amount: null, IsNew: true), change);
    }



    [Theory]
    [InlineData("22222222-2222-2222-2222-222222222222", "OV", 24)]
    [InlineData("11111111-1111-1111-1111-111111111111", "ov", 24)]
    [InlineData("11111111-1111-1111-1111-111111111111", "OV", 25)]
    public void ChangeOf_when_the_resort_the_room_or_the_check_in_differs_is_new(string resort, string code, int day)
    {
        var previous = PreviousTotals.Of([new(new RoomKey(Resort, "OV", CheckIn), 4300m)]);

        var change = previous.ChangeOf(new RoomKey(Guid.Parse(resort), code, new DateOnly(2027, 2, day)), 4100m);

        Assert.True(change.IsNew);
    }



    [Theory]
    [InlineData(4300, 4500)]
    [InlineData(4500, 4300)]
    public void Of_when_a_room_is_listed_twice_keeps_its_lowest_total(double first, double second)
    {
        var room = new RoomKey(Resort, "OV", CheckIn);

        var previous = PreviousTotals.Of
        (
            [
                new(room, (decimal)first),
                new(new RoomKey(OtherResort, "OV", CheckIn), 9000m),
                new(room, (decimal)second),
            ]
        );

        Assert.Equal(-200m, previous.ChangeOf(room, 4100m).Amount);
    }



    [Fact]
    public void Of_when_the_totals_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("totals", () => PreviousTotals.Of(null!));
    }
}
