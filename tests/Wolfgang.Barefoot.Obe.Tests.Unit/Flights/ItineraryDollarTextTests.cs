using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// The fare is the card's price text and nothing else: a <c>$</c> in another part of an itinerary
/// card is never read as the fare, and a price text that holds more than the one total is an error
/// for that card (Barefoot#84).
/// </summary>
public sealed class ItineraryDollarTextTests
{
    private static readonly LegTexts Out = new
    (
        "American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy (Q)",
        "Departing:\n06:00 AM Philadelphia Intl Arpt (PHL)",
        "Arriving:\n01:49 PM Hewanorra Intl (UVF)"
    );

    private static readonly LegTexts Back = new
    (
        "American Airlines Flight # 823\nSunday, Aug 16, 2026\nStandard Economy (Q)",
        "Departing:\n03:29 PM Hewanorra Intl (UVF)",
        "Arriving:\n08:30 PM Philadelphia Intl Arpt (PHL)"
    );

    private static readonly ItineraryTexts Card = new
    (
        "$15,750.66",
        new DirectionTexts("0 Stops", OvernightText: null, [Out]),
        new DirectionTexts("0 Stops", OvernightText: null, [Back])
    );



    [Fact]
    public void TryRead_when_the_card_holds_together_reads_the_fare_from_the_price_text()
    {
        Assert.True(ItineraryReader.TryRead(Card, "RP", out var itinerary, out _));
        Assert.Equal(15_750.66m, itinerary.TotalAmount);
    }



    [Theory]
    [InlineData("$15,750.66 $7,875.33")]
    [InlineData("$7,875.33 per person")]
    [InlineData("Save $200 $15,750.66")]
    [InlineData("$15,750.66 + $199 taxes")]
    public void TryRead_when_the_price_text_holds_more_than_the_total_says_so(string priceText)
    {
        AssertRefused(Card with { PriceText = priceText }, "The room-and-flights total is not one amount in dollars.");
    }



    [Fact]
    public void TryRead_when_the_stops_hold_an_amount_says_they_do_not_read()
    {
        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { StopsText = "0 Stops $99" } },
            "The outbound stops are not a count of stops."
        );
    }



    [Fact]
    public void TryRead_when_the_cabin_line_holds_an_amount_names_the_leg()
    {
        var leg = Out with { FlightNumberText = "American Airlines Flight # 1252\nSunday, Aug 09, 2026\nStandard Economy ($89)" };

        AssertRefused
        (
            Card with { Outbound = Card.Outbound with { Legs = [leg] } },
            "Leg 1 of the outbound direction: The cabin line is not a cabin and a fare code."
        );
    }



    private static void AssertRefused(ItineraryTexts texts, string expected)
    {
        Assert.False(ItineraryReader.TryRead(texts, "RP", out ScrapedItinerary? itinerary, out var error));
        Assert.Null(itinerary);
        Assert.Equal(expected, error);
    }
}
