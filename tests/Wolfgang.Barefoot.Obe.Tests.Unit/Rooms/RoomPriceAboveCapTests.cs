using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Rooms;

/// <summary>
/// A room card whose price is above $99,999.99 is skipped, and the rest of the list is read; a
/// card that does not read is still an error for the lookup (Barefoot#916).
/// </summary>
public sealed class RoomPriceAboveCapTests
{
    private static readonly RoomCardTexts Rondoval = new
    (
        "Grande Rondoval Butler Suite with Private Pool Sanctuary",
        "Butler Level",
        "RP",
        "Room All\u2013Inclusive Price: $14,044",
        StatusText: null
    );

    private static readonly RoomCardTexts Bungalow = new("Overwater Honeymoon Butler Bungalow", "Butler Level", "OWB", "$128,418.50", "4 ROOMS LEFT");



    [Fact]
    public void TryRead_when_the_price_is_above_the_cap_names_the_price_and_gives_no_room()
    {
        Assert.True(RoomCardReader.TryRead(Bungalow, out var room, out var priceAboveCap, out var error));
        Assert.Null(room);
        Assert.Equal("$128,418.50", priceAboveCap);
        Assert.Null(error);
    }



    [Fact]
    public void TryRead_when_the_labelled_price_is_above_the_cap_names_it_without_the_label()
    {
        var texts = Rondoval with { PriceText = "Room All\u2013Inclusive Price: $100,000" };

        Assert.True(RoomCardReader.TryRead(texts, out _, out var priceAboveCap, out _));
        Assert.Equal("$100,000", priceAboveCap);
    }



    [Fact]
    public void TryRead_when_the_price_is_read_gives_the_room_and_no_price_above_the_cap()
    {
        Assert.True(RoomCardReader.TryRead(Rondoval, out var room, out var priceAboveCap, out _));
        Assert.Equal(14_044m, room!.TotalAmount);
        Assert.Null(priceAboveCap);
    }



    [Fact]
    public void TryRead_when_a_card_above_the_cap_does_not_read_otherwise_is_an_error()
    {
        Assert.False(RoomCardReader.TryRead(Bungalow with { CodeText = "owb" }, out _, out var priceAboveCap, out var error));
        Assert.Null(priceAboveCap);
        Assert.Equal("The category code is not two or three capital letters and digits.", error);
    }



    [Fact]
    public void TryRead_when_it_cannot_skip_says_the_price_is_above_the_cap()
    {
        Assert.False(RoomCardReader.TryRead(Bungalow, out ScrapedRoom? room, out var error));
        Assert.Null(room);
        Assert.Equal("The price is above $99,999.99, more than any price the site shows.", error);
    }



    [Fact]
    public void TryRead_when_a_list_has_a_card_above_the_cap_skips_it_and_reads_the_rest()
    {
        Assert.True(RoomListReader.TryRead([Rondoval, Bungalow], out var rooms, out var skipped, out var error));
        Assert.Null(error);
        Assert.Equal(["RP"], rooms.Select(room => room.CategoryCode));
        Assert.Equal([new SkippedPrice(2, "OWB", "$128,418.50")], skipped);
    }



    [Fact]
    public void TryRead_when_every_card_is_above_the_cap_gives_no_rooms_and_names_them_all()
    {
        Assert.True(RoomListReader.TryRead([Bungalow, Bungalow with { CodeText = "OW2" }], out var rooms, out var skipped, out _));
        Assert.Empty(rooms);
        Assert.Equal([1, 2], skipped.Select(card => card.CardNumber));
    }



    [Fact]
    public void TryRead_when_no_card_is_above_the_cap_names_none()
    {
        Assert.True(RoomListReader.TryRead([Rondoval], out _, out var skipped, out _));
        Assert.Empty(skipped);
    }



    [Fact]
    public void TryRead_when_a_skipped_card_repeats_a_category_code_is_an_error()
    {
        Assert.False(RoomListReader.TryRead([Rondoval, Bungalow with { CodeText = "RP" }], out var rooms, out var skipped, out var error));
        Assert.Null(rooms);
        Assert.Empty(skipped);
        Assert.Equal("Card 2 repeats the category code RP.", error);
    }



    [Fact]
    public void TryRead_when_a_list_has_a_card_that_does_not_read_is_still_an_error()
    {
        var garbled = Rondoval with { CodeText = "RX", PriceText = "$12,34" };

        Assert.False(RoomListReader.TryRead([Bungalow, garbled], out _, out var skipped, out var error));
        Assert.Empty(skipped);
        Assert.Equal("Card 2: The price is not one amount in dollars.", error);
    }



    [Fact]
    public void TryRead_when_the_list_cannot_skip_says_which_card_is_above_the_cap()
    {
        Assert.False(RoomListReader.TryRead([Rondoval, Bungalow], out var rooms, out var error));
        Assert.Null(rooms);
        Assert.Equal("Card 2: The price is above $99,999.99, more than any price the site shows.", error);
    }
}
