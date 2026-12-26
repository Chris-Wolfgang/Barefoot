using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// An itinerary card whose total is above $99,999.99 is skipped, and the rest of the step is read;
/// a card that does not read is still an error for the lookup (Barefoot#916).
/// </summary>
public sealed class ItineraryTotalAboveCapTests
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

    private static readonly ItineraryTexts Costly = Card with { PriceText = "$215,750.66" };



    [Fact]
    public void TryRead_when_the_total_is_above_the_cap_names_it_and_gives_no_itinerary()
    {
        Assert.True(ItineraryReader.TryRead(Costly, "RP", out var itinerary, out var totalAboveCap, out var error));
        Assert.Null(itinerary);
        Assert.Equal("$215,750.66", totalAboveCap);
        Assert.Null(error);
    }



    [Fact]
    public void TryRead_when_the_total_is_read_gives_the_itinerary_and_no_total_above_the_cap()
    {
        Assert.True(ItineraryReader.TryRead(Card, "RP", out var itinerary, out var totalAboveCap, out _));
        Assert.Equal(15_750.66m, itinerary!.TotalAmount);
        Assert.Null(totalAboveCap);
    }



    [Fact]
    public void TryRead_when_a_card_above_the_cap_does_not_read_otherwise_is_an_error()
    {
        var texts = Costly with { Return = Costly.Return with { StopsText = "1 Stop" } };

        Assert.False(ItineraryReader.TryRead(texts, "RP", out _, out var totalAboveCap, out var error));
        Assert.Null(totalAboveCap);
        Assert.NotNull(error);
    }



    [Fact]
    public void TryRead_when_the_total_is_no_amount_is_still_an_error()
    {
        Assert.False(ItineraryReader.TryRead(Card with { PriceText = "$15,75" }, "RP", out _, out var totalAboveCap, out var error));
        Assert.Null(totalAboveCap);
        Assert.Equal("The room-and-flights total is not one amount in dollars.", error);
    }



    [Fact]
    public void TryRead_when_it_cannot_skip_says_the_total_is_above_the_cap()
    {
        Assert.False(ItineraryReader.TryRead(Costly, "RP", out ScrapedItinerary? itinerary, out var error));
        Assert.Null(itinerary);
        Assert.Equal("The room-and-flights total is above $99,999.99, more than any price the site shows.", error);
    }



    [Fact]
    public void TryRead_when_the_step_has_a_card_above_the_cap_skips_it_and_reads_the_rest()
    {
        var step = Step(Card, Costly);

        Assert.True(ItineraryListReader.TryRead(step, "PHL", "UVF", "RP", out var itineraries, out var skipped, out var error));
        Assert.Null(error);
        Assert.Equal([15_750.66m], itineraries.Select(itinerary => itinerary.TotalAmount));
        Assert.Equal([new SkippedPrice(2, "RP", "$215,750.66")], skipped);
    }



    [Fact]
    public void TryRead_when_no_card_is_above_the_cap_names_none()
    {
        Assert.True(ItineraryListReader.TryRead(Step(Card), "PHL", "UVF", "RP", out _, out var skipped, out _));
        Assert.Empty(skipped);
    }



    [Fact]
    public void TryRead_when_the_step_has_a_card_that_does_not_read_is_still_an_error()
    {
        var step = Step(Costly, Card with { PriceText = "$15,75" });

        Assert.False(ItineraryListReader.TryRead(step, "PHL", "UVF", "RP", out var itineraries, out var skipped, out var error));
        Assert.Null(itineraries);
        Assert.Empty(skipped);
        Assert.Equal("Card 2: The room-and-flights total is not one amount in dollars.", error);
    }



    [Fact]
    public void TryRead_when_the_step_cannot_skip_says_which_card_is_above_the_cap()
    {
        Assert.False(ItineraryListReader.TryRead(Step(Card, Costly), "PHL", "UVF", "RP", out var itineraries, out var error));
        Assert.Null(itineraries);
        Assert.Equal("Card 2: The room-and-flights total is above $99,999.99, more than any price the site shows.", error);
    }



    private static ItineraryListTexts Step(params ItineraryTexts[] cards)
    {
        return new ItineraryListTexts
        (
            "PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)",
            cards.Length == 1 ? "1 ROUNDTRIP MATCHING YOUR PREFERENCES" : $"{cards.Length} ROUNDTRIPS MATCHING YOUR PREFERENCES",
            cards
        );
    }
}
