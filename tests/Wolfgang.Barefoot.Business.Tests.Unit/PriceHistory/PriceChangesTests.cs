using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.Tests.Unit.PriceHistory;

/// <summary>
/// A capture's change is measured against the capture before it that has a price: of the total
/// when an airport was asked for, of the room otherwise (DESIGN §12, Price history).
/// </summary>
public sealed class PriceChangesTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);



    [Fact]
    public void Of_when_no_airport_was_asked_for_is_the_change_of_the_room_price()
    {
        var changed = PriceChanges.Of
        (
            [Capture(0, 4100m, 600m), Capture(1, 4000m, 900m), Capture(2, 4250.50m, 100m)],
            withAirfare: false
        );

        Assert.Equal([null, -100m, 250.50m], changed.Select(capture => capture.ChangeAmount));
    }



    [Fact]
    public void Of_when_an_airport_was_asked_for_is_the_change_of_the_total()
    {
        var changed = PriceChanges.Of
        (
            [Capture(0, 4100m, 600m), Capture(1, 4000m, 900m), Capture(2, 4250.50m, 100m)],
            withAirfare: true
        );

        Assert.Equal([null, 200m, -549.50m], changed.Select(capture => capture.ChangeAmount));
    }



    [Fact]
    public void Of_when_a_capture_has_no_price_gives_it_no_change_and_compares_the_next_with_the_one_before()
    {
        var changed = PriceChanges.Of
        (
            [Capture(0, 4100m, null), Capture(1, null, null), Capture(2, 4000m, null)],
            withAirfare: false
        );

        Assert.Equal([null, null, -100m], changed.Select(capture => capture.ChangeAmount));
    }



    [Fact]
    public void Of_when_the_first_captures_have_no_price_starts_at_the_first_that_has_one()
    {
        var changed = PriceChanges.Of
        (
            [Capture(0, null, null), Capture(1, 4100m, null), Capture(2, 4100m, null)],
            withAirfare: false
        );

        Assert.Equal([null, null, 0m], changed.Select(capture => capture.ChangeAmount));
    }



    [Fact]
    public void Of_when_an_airport_was_asked_for_treats_a_capture_without_airfare_as_one_without_a_price()
    {
        var changed = PriceChanges.Of
        (
            [Capture(0, 4100m, 600m), Capture(1, 4000m, null), Capture(2, 4000m, 650m)],
            withAirfare: true
        );

        Assert.Equal([null, null, -50m], changed.Select(capture => capture.ChangeAmount));
    }



    [Fact]
    public void Of_when_given_captures_keeps_them_and_their_order()
    {
        PriceCaptureResponse[] captures = [Capture(0, 4100m, 600m), Capture(1, 4000m, 900m)];

        var changed = PriceChanges.Of(captures, withAirfare: false);

        Assert.Equal(captures[0], changed[0]);
        Assert.Equal(captures[1] with { ChangeAmount = -100m }, changed[1]);
    }



    [Fact]
    public void Of_when_a_capture_already_carries_a_change_replaces_it()
    {
        var changed = PriceChanges.Of([Capture(0, 4100m, null) with { ChangeAmount = 5m }], withAirfare: false);

        Assert.Null(Assert.Single(changed).ChangeAmount);
    }



    [Fact]
    public void Of_when_the_captures_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("captures", () => PriceChanges.Of(null!, withAirfare: false));
    }



    private static PriceCaptureResponse Capture(int day, decimal? room, decimal? fare)
    {
        return new PriceCaptureResponse(Day1.AddDays(day), room, fare, room + fare, ChangeAmount: null);
    }
}
