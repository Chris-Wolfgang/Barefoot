using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// The total of a room card is the room, plus the cheapest airfare when there is one, and is
/// compared with the most the search wants to pay (DESIGN §4 and §9).
/// </summary>
public sealed class RoomTotalTests
{
    [Fact]
    public void Of_when_there_is_no_airfare_is_the_room_alone_with_no_note()
    {
        var total = RoomTotal.Of(4100.50m, []);

        Assert.Equal(4100.50m, total.Amount);
        Assert.Null(total.Note);
    }



    [Fact]
    public void Of_when_there_is_airfare_adds_the_first_which_is_the_cheapest_and_names_its_airport()
    {
        DigestFlightPrice[] fares = [new("HHH", 640.10m), new("AAA", 912.40m)];

        var total = RoomTotal.Of(4100.50m, fares);

        Assert.Equal(4740.60m, total.Amount);
        Assert.Equal("with flights from HHH", total.Note);
    }



    [Fact]
    public void Of_when_the_airfare_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("fares", () => RoomTotal.Of(1m, null!));
    }



    [Theory]
    [InlineData(5000, true)]
    [InlineData(4740.60, true)]
    [InlineData(4740.59, false)]
    [InlineData(0, false)]
    public void IsWithin_when_a_limit_is_set_compares_the_total_with_it(double limit, bool expected)
    {
        var total = new RoomTotal(4740.60m, "with flights from HHH");

        Assert.Equal(expected, total.IsWithin((decimal)limit));
    }



    [Fact]
    public void IsWithin_when_no_limit_is_set_is_true()
    {
        Assert.True(new RoomTotal(1_000_000m, Note: null).IsWithin(maxTotalAmount: null));
    }
}
