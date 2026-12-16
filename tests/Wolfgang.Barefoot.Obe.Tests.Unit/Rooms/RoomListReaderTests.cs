using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Rooms;

/// <summary>
/// A room list is read card by card and checked as a whole (DESIGN §3; Barefoot#85).
/// </summary>
public sealed class RoomListReaderTests
{
    private static readonly RoomCardTexts Rondoval = new
    (
        "Grande Rondoval Butler Suite with Private Pool Sanctuary",
        "Butler Level",
        "RP",
        "Room All\u2013Inclusive Price: $14,044",
        StatusText: null
    );

    private static readonly RoomCardTexts Bungalow = new("Overwater Honeymoon Butler Bungalow", "Butler Level", "OWB", "$28,418", "4 ROOMS LEFT");

    private static readonly RoomCardTexts Oceanview = new("Caribbean Luxury Oceanview", "Luxury Level", "LX", PriceText: null, "SOLD OUT for your dates");



    [Fact]
    public void TryRead_when_every_card_reads_gives_the_rooms_in_page_order()
    {
        Assert.True(RoomListReader.TryRead([Rondoval, Bungalow, Oceanview], out var rooms, out var error));
        Assert.Null(error);
        Assert.Equal(["RP", "OWB", "LX"], rooms.Select(room => room.CategoryCode));
    }



    [Fact]
    public void TryRead_when_the_list_is_empty_says_so()
    {
        Assert.False(RoomListReader.TryRead([], out var rooms, out var error));
        Assert.Null(rooms);
        Assert.Equal("The room list has no cards.", error);
    }



    [Fact]
    public void TryRead_when_a_card_does_not_read_names_the_card()
    {
        Assert.False(RoomListReader.TryRead([Rondoval, Bungalow with { PriceText = null }], out var rooms, out var error));
        Assert.Null(rooms);
        Assert.Equal("Card 2: The card is not sold out and shows no price.", error);
    }



    [Fact]
    public void TryRead_when_two_cards_share_a_code_says_so()
    {
        Assert.False(RoomListReader.TryRead([Rondoval, Bungalow, Rondoval with { Name = "Other" }], out var rooms, out var error));
        Assert.Null(rooms);
        Assert.Equal("Card 3 repeats the category code RP.", error);
    }



    [Fact]
    public void TryRead_when_the_cards_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("cards", () => RoomListReader.TryRead(null!, out _, out _));
    }



    [Fact]
    public void RoomToReachFlights_when_rooms_are_priced_takes_the_cheapest()
    {
        Assert.True(RoomListReader.TryRead([Bungalow, Oceanview, Rondoval], out var rooms, out _));

        Assert.Equal("RP", RoomListReader.RoomToReachFlights(rooms)?.CategoryCode);
    }



    [Fact]
    public void RoomToReachFlights_when_two_rooms_cost_the_same_takes_the_lower_code()
    {
        Assert.True(RoomListReader.TryRead([Rondoval with { CodeText = "ZZ" }, Rondoval with { CodeText = "AA" }], out var rooms, out _));

        Assert.Equal("AA", RoomListReader.RoomToReachFlights(rooms)?.CategoryCode);
    }



    [Fact]
    public void RoomToReachFlights_when_every_room_is_sold_out_gives_nothing()
    {
        Assert.Null(RoomListReader.RoomToReachFlights([Sold("LX"), Sold("GL")]));
        Assert.Null(RoomListReader.RoomToReachFlights([]));
    }



    [Fact]
    public void RoomToReachFlights_when_an_open_room_has_no_price_passes_it_over()
    {
        var unpriced = new ScrapedRoom("AA", "Room", "Club", null, false, null, null, null, []);
        Assert.True(RoomListReader.TryRead([Rondoval], out var rooms, out _));

        Assert.Equal("RP", RoomListReader.RoomToReachFlights([unpriced, .. rooms])?.CategoryCode);
    }



    [Fact]
    public void RoomToReachFlights_when_the_rooms_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("rooms", () => RoomListReader.RoomToReachFlights(null!));
    }



    private static ScrapedRoom Sold(string code) => new(code, "Room", "Club", null, true, null, null, null, []);
}
