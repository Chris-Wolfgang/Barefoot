using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Rooms;

/// <summary>
/// A <c>$</c> anywhere but the price text is never read as the price, and a price text that holds
/// more than the one amount is an error for that card (Barefoot#84).
/// </summary>
public sealed class RoomCardDollarTextTests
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
    public void TryRead_when_the_name_holds_an_amount_reads_the_price_from_the_price_text_only()
    {
        var texts = Priced with { Name = "Butler Suite with $500 Resort Credit" };

        Assert.True(RoomCardReader.TryRead(texts, out var room, out _));
        Assert.Equal(14_044m, room.TotalAmount);
        Assert.Equal("Butler Suite with $500 Resort Credit", room.Name);
    }



    [Fact]
    public void TryRead_when_the_status_is_an_amount_says_the_availability_does_not_read()
    {
        AssertRefused(Priced with { StatusText = "Save $500" }, "The availability is neither sold out nor a count of rooms left.");
    }



    [Fact]
    public void TryRead_when_the_card_shows_an_amount_only_outside_the_price_text_says_it_shows_no_price()
    {
        AssertRefused(Priced with { Name = "Butler Suite from $14,044", PriceText = null }, "The card is not sold out and shows no price.");
    }



    [Theory]
    [InlineData("Room All\u2013Inclusive Price: $14,044 Save $500")]
    [InlineData("Room All\u2013Inclusive Price: $14,044 per person")]
    [InlineData("Was $15,000 Room All\u2013Inclusive Price: $14,044")]
    [InlineData("$14,044$500")]
    public void TryRead_when_the_price_text_holds_more_than_one_amount_says_so(string priceText)
    {
        AssertRefused(Priced with { PriceText = priceText }, "The price is not one amount in dollars.");
    }



    private static void AssertRefused(RoomCardTexts texts, string expected)
    {
        Assert.False(RoomCardReader.TryRead(texts, out ScrapedRoom? room, out var error));
        Assert.Null(room);
        Assert.Equal(expected, error);
    }
}
