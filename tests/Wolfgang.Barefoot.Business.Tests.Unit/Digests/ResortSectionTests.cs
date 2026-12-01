using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A resort's part of a digest: its cheapest total, the change since the run before, and its room
/// cards from cheapest to dearest (DESIGN §9).
/// </summary>
public sealed class ResortSectionTests
{
    private static readonly Uri Results = new("https://barefoot.example.com/results/1");

    private static readonly DateOnly March10 = new(2027, 3, 10);



    [Fact]
    public void Of_when_rooms_match_shows_them_cheapest_first_and_starts_from_the_cheapest()
    {
        DigestRoom[] rooms = [Room(6480m), Room(6142m), Room(6362m)];

        var section = ResortSection.Of("Example Bay", rooms, previousFromAmount: null, maxRoomCount: 5, Results);

        Assert.Equal("Example Bay", section.Name);
        Assert.Equal(6142m, section.FromAmount);
        Assert.Null(section.ChangeAmount);
        Assert.False(section.IsOffline);
        Assert.Equal([6142m, 6362m, 6480m], section.Rooms.Select(room => room.TotalAmount));
        Assert.Equal(0, section.MoreCount);
        Assert.Same(Results, section.ResultsUrl);
    }



    [Fact]
    public void Of_when_rooms_have_the_same_total_orders_them_by_check_in_and_then_by_name()
    {
        DigestRoom[] rooms =
        [
            Room(6000m, "Villa", March10.AddDays(1)),
            Room(6000m, "Villa", March10),
            Room(6000m, "Suite", March10),
            Room(6000m, "suite", March10),
        ];

        var section = ResortSection.Of("Example Bay", rooms, previousFromAmount: null, maxRoomCount: 5, Results);

        Assert.Equal
        (
            [("Suite", March10), ("Villa", March10), ("suite", March10), ("Villa", March10.AddDays(1))],
            section.Rooms.Select(room => (room.RoomName, room.CheckIn))
        );
    }



    [Theory]
    [InlineData(3, 3, 0)]
    [InlineData(2, 2, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(0, 0, 3)]
    [InlineData(9, 3, 0)]
    public void Of_when_more_rooms_match_than_are_shown_counts_the_rest(int maxRoomCount, int shown, int more)
    {
        DigestRoom[] rooms = [Room(6480m), Room(6142m), Room(6362m)];

        var section = ResortSection.Of("Example Bay", rooms, previousFromAmount: null, maxRoomCount, Results);

        Assert.Equal(shown, section.Rooms.Count);
        Assert.Equal(more, section.MoreCount);
        Assert.Equal(6142m, section.FromAmount);
    }



    [Theory]
    [InlineData(6300, -158)]
    [InlineData(6142, 0)]
    [InlineData(6000, 142)]
    public void Of_when_the_run_before_had_a_cheapest_total_gives_the_change_from_it(double previous, double change)
    {
        var section = ResortSection.Of("Example Bay", [Room(6142m), Room(6480m)], (decimal)previous, maxRoomCount: 5, Results);

        Assert.Equal((decimal)change, section.ChangeAmount);
    }



    [Fact]
    public void Of_when_nothing_matches_has_no_price_no_change_and_no_rooms()
    {
        var section = ResortSection.Of("Example Bay", [], previousFromAmount: 6300m, maxRoomCount: 5, Results);

        Assert.Null(section.FromAmount);
        Assert.Null(section.ChangeAmount);
        Assert.Empty(section.Rooms);
        Assert.Equal(0, section.MoreCount);
        Assert.False(section.IsOffline);
    }



    [Fact]
    public void Of_when_an_argument_is_missing_or_out_of_range_throws()
    {
        Assert.Throws<ArgumentException>("name", () => ResortSection.Of(" ", [], null, 5, Results));
        Assert.Throws<ArgumentNullException>("name", () => ResortSection.Of(null!, [], null, 5, Results));
        Assert.Throws<ArgumentNullException>("matching", () => ResortSection.Of("Example Bay", null!, null, 5, Results));
        Assert.Throws<ArgumentOutOfRangeException>("maxRoomCount", () => ResortSection.Of("Example Bay", [], null, -1, Results));
        Assert.Throws<ArgumentNullException>("resultsUrl", () => ResortSection.Of("Example Bay", [], null, 5, null!));
    }



    [Fact]
    public void Offline_when_given_a_resort_has_no_price_no_rooms_and_says_it_is_offline()
    {
        var section = ResortSection.Offline("Example Cove", Results);

        Assert.Equal("Example Cove", section.Name);
        Assert.True(section.IsOffline);
        Assert.Null(section.FromAmount);
        Assert.Null(section.ChangeAmount);
        Assert.Empty(section.Rooms);
        Assert.Equal(0, section.MoreCount);
        Assert.Same(Results, section.ResultsUrl);
    }



    [Fact]
    public void Offline_when_an_argument_is_missing_throws()
    {
        Assert.Throws<ArgumentException>("name", () => ResortSection.Offline("", Results));
        Assert.Throws<ArgumentNullException>("name", () => ResortSection.Offline(null!, Results));
        Assert.Throws<ArgumentNullException>("resultsUrl", () => ResortSection.Offline("Example Cove", null!));
    }



    private static DigestRoom Room(decimal total, string name = "Beachfront Villa", DateOnly? checkIn = null)
    {
        return new DigestRoom
        (
            total,
            TotalNote: null,
            name,
            [],
            checkIn ?? March10,
            7,
            total,
            PreviousRoomAmount: null,
            Promotion: null,
            []
        );
    }
}
