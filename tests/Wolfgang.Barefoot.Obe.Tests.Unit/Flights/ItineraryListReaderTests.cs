using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Flights;

/// <summary>
/// The Flights step is read only when it is for the airports asked about and every card it counts
/// was read (DESIGN §3; Barefoot#85).
/// </summary>
public sealed class ItineraryListReaderTests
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

    private static readonly ItineraryListTexts Step = new
    (
        "PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)",
        "2 ROUNDTRIPS MATCHING YOUR PREFERENCES",
        [Card, Card with { PriceText = "$16,001.10" }]
    );



    [Fact]
    public void TryRead_when_the_step_is_the_one_asked_for_gives_every_itinerary()
    {
        Assert.True(ItineraryListReader.TryRead(Step, "PHL", "UVF", "RP", out var itineraries, out var error));
        Assert.Null(error);
        Assert.Equal([15_750.66m, 16_001.10m], itineraries.Select(itinerary => itinerary.TotalAmount));
        Assert.All(itineraries, itinerary => Assert.Equal("RP", itinerary.RoomCategoryCode));
    }



    [Fact]
    public void TryRead_when_no_round_trip_matches_gives_none()
    {
        var step = Step with { CountText = "0 ROUNDTRIPS MATCHING YOUR PREFERENCES", Cards = [] };

        Assert.True(ItineraryListReader.TryRead(step, "PHL", "UVF", "RP", out var itineraries, out _));
        Assert.Empty(itineraries);
    }



    [Fact]
    public void TryRead_when_the_heading_does_not_read_says_so()
    {
        AssertRefused(Step with { HeadingText = "SELECT FLIGHTS" }, "The Flights heading is not two airports.");
    }



    [Theory]
    [InlineData("NEWARK (EWR) - ST LUCIA HEWANORRA (UVF)", "The Flights step is for EWR to UVF, not PHL to UVF.")]
    [InlineData("PHILADELPHIA (PHL) - ANTIGUA (ANU)", "The Flights step is for PHL to ANU, not PHL to UVF.")]
    public void TryRead_when_the_step_is_for_other_airports_says_so(string heading, string expected)
    {
        AssertRefused(Step with { HeadingText = heading }, expected);
    }



    [Fact]
    public void TryRead_when_the_count_does_not_read_says_so()
    {
        AssertRefused(Step with { CountText = "2 ROUNDTRIPS" }, "The round-trip count is not a count.");
    }



    [Fact]
    public void TryRead_when_fewer_cards_were_read_than_the_page_counts_says_so()
    {
        AssertRefused(Step with { Cards = [Card] }, "The page says 2 round trips and 1 cards were read.");
    }



    [Fact]
    public void TryRead_when_the_cards_are_missing_counts_none()
    {
        AssertRefused(Step with { Cards = null }, "The page says 2 round trips and 0 cards were read.");
    }



    [Fact]
    public void TryRead_when_a_card_does_not_read_names_the_card()
    {
        AssertRefused
        (
            Step with { Cards = [Card, Card with { PriceText = "$16,001.1" }] },
            "Card 2: The room-and-flights total is not one amount in dollars."
        );
    }



    [Fact]
    public void TryRead_when_an_argument_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("texts", () => ItineraryListReader.TryRead(null!, "PHL", "UVF", "RP", out _, out _));
        Assert.Throws<ArgumentNullException>("departureCode", () => ItineraryListReader.TryRead(Step, null!, "UVF", "RP", out _, out _));
        Assert.Throws<ArgumentNullException>("gatewayCode", () => ItineraryListReader.TryRead(Step, "PHL", null!, "RP", out _, out _));
        Assert.Throws<ArgumentNullException>("roomCategoryCode", () => ItineraryListReader.TryRead(Step, "PHL", "UVF", null!, out _, out _));
        Assert.Throws<ArgumentNullException>
        (
            "roomCategoryCode",
            () => ItineraryListReader.TryRead(Step with { HeadingText = "No heading" }, "PHL", "UVF", null!, out _, out _)
        );
    }



    private static void AssertRefused(ItineraryListTexts texts, string expected)
    {
        Assert.False(ItineraryListReader.TryRead(texts, "PHL", "UVF", "RP", out var itineraries, out var error));
        Assert.Null(itineraries);
        Assert.Equal(expected, error);
    }
}
