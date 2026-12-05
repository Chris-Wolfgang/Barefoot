using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.Tests.Unit.PriceHistory;

/// <summary>
/// A price history lists one capture per run, oldest first, and a capture without a price stays
/// in the list as a gap (DESIGN §12, Price history).
/// </summary>
public sealed class PriceCapturesTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Day2 = Day1.AddDays(1);

    private static readonly DateTimeOffset Day3 = Day1.AddDays(2);



    [Fact]
    public void Of_when_given_prices_lists_the_captures_oldest_first()
    {
        var captures = PriceCaptures.Of
        (
            [new(Day3, 4300m, null), new(Day1, 4100m, null), new(Day2, 4200m, null)]
        );

        Assert.Equal([Day1, Day2, Day3], captures.Select(capture => capture.CapturedUtc));
        Assert.Equal([4100m, 4200m, 4300m], captures.Select(capture => capture.RoomAmount));
    }



    [Fact]
    public void Of_when_two_captures_share_an_instant_keeps_them_in_the_order_given()
    {
        var captures = PriceCaptures.Of([new(Day1, 2m, null), new(Day1, 1m, null)]);

        Assert.Equal([2m, 1m], captures.Select(capture => capture.RoomAmount));
    }



    [Fact]
    public void Of_when_a_capture_has_a_room_and_an_airfare_totals_them()
    {
        var capture = Assert.Single(PriceCaptures.Of([new(Day1, 4100.50m, 640.10m)]));

        Assert.Equal(new PriceCaptureResponse(Day1, 4100.50m, 640.10m, 4740.60m, ChangeAmount: null), capture);
    }



    [Theory]
    [InlineData(4100.50, null)]
    [InlineData(null, 640.10)]
    [InlineData(null, null)]
    public void Of_when_the_room_or_the_airfare_is_missing_has_no_total(double? room, double? fare)
    {
        var capture = Assert.Single(PriceCaptures.Of([new(Day1, (decimal?)room, (decimal?)fare)]));

        Assert.Null(capture.TotalAmount);
        Assert.Equal((decimal?)room, capture.RoomAmount);
        Assert.Equal((decimal?)fare, capture.CheapestFareAmount);
    }



    [Fact]
    public void Of_when_there_are_no_prices_is_empty()
    {
        Assert.Empty(PriceCaptures.Of([]));
    }



    [Fact]
    public void Of_when_the_prices_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("prices", () => PriceCaptures.Of(null!));
    }
}
