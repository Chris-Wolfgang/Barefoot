using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Rooms;

/// <summary>
/// A room card is read exactly and has to make sense as a whole (DESIGN §3; Barefoot#84,
/// Barefoot#85). The texts are the cards captured for docs/API-NOTES.md.
/// </summary>
public sealed class RoomCardReaderTests
{
    private static readonly RoomCardTexts Priced = new
    (
        "Grande Rondoval Butler Suite with Private Pool Sanctuary",
        "Butler Level",
        "RP",
        "Room All\u2013Inclusive Price: $14,044",
        StatusText: null
    );



    [Fact]
    public void TryRead_when_the_card_shows_a_price_builds_the_room()
    {
        Assert.True(RoomCardReader.TryRead(Priced, out var room, out var error));
        Assert.Null(error);
        Assert.Equal("RP", room.CategoryCode);
        Assert.Equal("Grande Rondoval Butler Suite with Private Pool Sanctuary", room.Name);
        Assert.Equal("Butler", room.Level);
        Assert.Equal(14_044m, room.TotalAmount);
        Assert.False(room.IsSoldOut);
        Assert.Null(room.RemainingRoomCount);
        Assert.Null(room.View);
        Assert.Null(room.Type);
        Assert.Empty(room.Features);
    }



    [Fact]
    public void TryRead_when_the_card_shows_rooms_left_and_a_bare_price_reads_both()
    {
        var texts = new RoomCardTexts("Overwater Honeymoon Butler Bungalow", "Butler Level", "OWB", "$28,418", "4 ROOMS LEFT");

        Assert.True(RoomCardReader.TryRead(texts, out var room, out _));
        Assert.Equal(28_418m, room.TotalAmount);
        Assert.Equal(4, room.RemainingRoomCount);
    }



    [Fact]
    public void TryRead_when_the_card_is_sold_out_builds_a_room_with_no_price()
    {
        var texts = new RoomCardTexts("Caribbean Luxury Oceanview", "Luxury Level", "LX", PriceText: null, "SOLD OUT for your dates");

        Assert.True(RoomCardReader.TryRead(texts, out var room, out _));
        Assert.True(room.IsSoldOut);
        Assert.Null(room.TotalAmount);
        Assert.Null(room.RemainingRoomCount);
    }



    [Fact]
    public void TryRead_when_the_price_has_cents_reads_them()
    {
        var texts = Priced with { PriceText = "$4,918.50", CodeText = "1BL" };

        Assert.True(RoomCardReader.TryRead(texts, out var room, out _));
        Assert.Equal(4_918.50m, room.TotalAmount);
        Assert.Equal("1BL", room.CategoryCode);
    }



    [Theory]
    [InlineData("", "The room has no name on one line.")]
    [InlineData(" Suite", "The room has no name on one line.")]
    [InlineData("Suite\nRoom Details", "The room has no name on one line.")]
    public void TryRead_when_the_name_does_not_read_says_so(string name, string expected)
    {
        AssertRefused(Priced with { Name = name }, expected);
    }



    [Theory]
    [InlineData("Butler")]
    [InlineData("butler Level")]
    [InlineData("Category Level: Butler Level")]
    [InlineData("Butler Level ")]
    public void TryRead_when_the_level_does_not_read_says_so(string levelText)
    {
        AssertRefused(Priced with { LevelText = levelText }, "The category level is not '<level> Level'.");
    }



    [Theory]
    [InlineData("R")]
    [InlineData("RPXX")]
    [InlineData("rp")]
    [InlineData("R-P")]
    [InlineData("Category Code: RP")]
    public void TryRead_when_the_code_does_not_read_says_so(string codeText)
    {
        AssertRefused(Priced with { CodeText = codeText }, "The category code is not two or three capital letters and digits.");
    }



    [Theory]
    [InlineData(null, "SOLD OUT", "The availability is neither sold out nor a count of rooms left.")]
    [InlineData(null, "Sold out for your dates", "The availability is neither sold out nor a count of rooms left.")]
    [InlineData(null, null, "The card is not sold out and shows no price.")]
    [InlineData(null, "4 ROOMS LEFT", "The card is not sold out and shows no price.")]
    [InlineData("$14,044", "SOLD OUT for your dates", "The card is sold out and still shows a price.")]
    [InlineData("Room All-Inclusive Price: $14,044", null, "The price is not one amount in dollars.")]
    [InlineData("Room All\u2013Inclusive Price: 14,044", null, "The price is not one amount in dollars.")]
    [InlineData("$14,044 $15,750.66", null, "The price is not one amount in dollars.")]
    [InlineData("From $14,044", null, "The price is not one amount in dollars.")]
    public void TryRead_when_the_availability_does_not_make_sense_says_so(string? priceText, string? statusText, string expected)
    {
        AssertRefused(Priced with { PriceText = priceText, StatusText = statusText }, expected);
    }



    [Fact]
    public void TryRead_when_the_texts_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("texts", () => RoomCardReader.TryRead(null!, out _, out _));
    }



    private static void AssertRefused(RoomCardTexts texts, string expected)
    {
        Assert.False(RoomCardReader.TryRead(texts, out ScrapedRoom? room, out var error));
        Assert.Null(room);
        Assert.Equal(expected, error);
    }
}
